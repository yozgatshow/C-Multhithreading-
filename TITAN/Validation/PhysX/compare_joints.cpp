// Measures the two ways to hold a robot together in PhysX 4.1 on the same mechanisms:
//   articulation  one tree solved in joint coordinates            (ArticulationBody in Unity)
//   joints        separate rigid bodies tied by D6 constraints    (Rigidbody + ConfigurableJoint in Unity)
// The results are the basis of PHYSICS_MODEL.md, section 3. Everything moves in the XY plane, gravity points along -Y.
#include <PxPhysicsAPI.h>

#include <algorithm>
#include <chrono>
#include <cmath>
#include <cstdio>
#include <vector>

using namespace physx;

namespace {

constexpr float GRAVITY = 9.81f;

PxDefaultAllocator allocator;
PxDefaultErrorCallback error_callback;
PxFoundation *foundation;
PxPhysics *physics;

struct Variant {
    const char *name;
    bool articulated;
    PxSolverType::Enum solver;
    int iterations; // position iterations, next to one velocity iteration
};

// Unity's defaults are the projected Gauss-Seidel solver, 6 position iterations and 1 velocity iteration.
constexpr Variant VARIANTS[] = {
    {"articulation", true, PxSolverType::ePGS, 6},
    {"articulation, TGS solver", true, PxSolverType::eTGS, 6},
    {"joints", false, PxSolverType::ePGS, 6},
    {"joints, 50 iterations", false, PxSolverType::ePGS, 50},
    {"joints, TGS solver", false, PxSolverType::eTGS, 6},
};

// A solid box and its connection to the previous body, or to the world for the first one. Positions are those at the start.
struct Body {
    float mass;
    PxVec3 size;
    PxVec3 centre;
    PxVec3 joint;
    bool hinged; // about Z; false means welded

    PxVec3 inertia() const
    {
        const PxVec3 s = size.multiply(size);
        return PxVec3(s.y + s.z, s.x + s.z, s.x + s.y) * (mass / 12.0f);
    }
};

class Mechanism {
public:
    Mechanism(const Variant &variant, const std::vector<Body> &bodies) : bodies_(bodies)
    {
        dispatcher_ = PxDefaultCpuDispatcherCreate(0);
        PxSceneDesc description(physics->getTolerancesScale());
        description.gravity = PxVec3(0.0f, -GRAVITY, 0.0f);
        description.cpuDispatcher = dispatcher_;
        description.filterShader = PxDefaultSimulationFilterShader;
        description.solverType = variant.solver;
        scene_ = physics->createScene(description);
        if (variant.articulated) {
            add_articulation(variant.iterations);
        } else {
            add_joints(variant.iterations);
        }
        start_energy_ = potential_energy();
    }

    Mechanism(const Mechanism &) = delete;

    ~Mechanism()
    {
        for (PxJoint *joint : joints_) {
            joint->release();
        }
        if (articulation_) {
            articulation_->release();
        } else {
            for (PxRigidBody *actor : actors_) {
                actor->release();
            }
        }
        scene_->release();
        dispatcher_->release();
    }

    // Pins a point of the last body to the world, which turns the chain into a loop. Only the position is locked: the rest of the
    // mechanism already keeps the bodies in their plane, and locking a direction twice disturbs the solver.
    void close_loop(const PxVec3 &point)
    {
        PxD6Joint *joint = PxD6JointCreate(
            *physics, actors_.back(), PxTransform(point - bodies_.back().centre), nullptr, PxTransform(point));
        joint->setMotion(PxD6Axis::eTWIST, PxD6Motion::eFREE);
        joint->setMotion(PxD6Axis::eSWING1, PxD6Motion::eFREE);
        joint->setMotion(PxD6Axis::eSWING2, PxD6Motion::eFREE);
        joints_.push_back(joint);
        loop_point_ = point;
        is_loop_ = true;
    }

    void step(float time_step)
    {
        scene_->simulate(time_step);
        scene_->fetchResults(true);
    }

    // Where a point that belonged to a body at the start is now. Body -1 is the world.
    PxVec3 moved(int body, const PxVec3 &start) const
    {
        return body < 0 ? start : actors_[body]->getGlobalPose().transform(start - bodies_[body].centre);
    }

    // Largest distance between the two halves of a joint, m.
    float largest_gap() const
    {
        const int last = static_cast<int>(bodies_.size()) - 1;
        float gap = is_loop_ ? (moved(last, loop_point_) - loop_point_).magnitude() : 0.0f;
        for (int i = 0; i <= last; i++) {
            gap = std::max(gap, (moved(i, bodies_[i].joint) - moved(i - 1, bodies_[i].joint)).magnitude());
        }
        return gap;
    }

    double kinetic_energy() const
    {
        double sum = 0.0;
        for (size_t i = 0; i < bodies_.size(); i++) {
            const float spin = actors_[i]->getAngularVelocity().z;
            sum += 0.5 * bodies_[i].mass * actors_[i]->getLinearVelocity().magnitudeSquared()
                + 0.5 * bodies_[i].inertia().z * spin * spin;
        }
        return sum;
    }

    // Energy gained or lost since the start, J. The mechanisms start at rest and nothing in them has friction.
    double energy_error() const { return std::abs(kinetic_energy() + potential_energy() - start_energy_); }

private:
    double potential_energy() const
    {
        double sum = 0.0;
        for (size_t i = 0; i < bodies_.size(); i++) {
            sum += bodies_[i].mass * GRAVITY * actors_[i]->getGlobalPose().p.y;
        }
        return sum;
    }

    void set_up(PxRigidBody *actor, const Body &body)
    {
        actor->setMass(body.mass);
        actor->setMassSpaceInertiaTensor(body.inertia());
        actor->setLinearDamping(0.0f);
        actor->setAngularDamping(0.0f);
        actor->setMaxAngularVelocity(1e4f);
        actors_.push_back(actor);
    }

    // Joint frame in a body whose centre started at the given place. Hinges turn about the X axis of this frame, which is world Z.
    static PxTransform frame(const PxVec3 &joint, const PxVec3 &centre)
    {
        return PxTransform(joint - centre, PxShortestRotation(PxVec3(1.0f, 0.0f, 0.0f), PxVec3(0.0f, 0.0f, 1.0f)));
    }

    void add_articulation(int iterations)
    {
        articulation_ = physics->createArticulationReducedCoordinate();
        articulation_->setArticulationFlag(PxArticulationFlag::eFIX_BASE, true);
        articulation_->setSolverIterationCounts(iterations, 1);
        articulation_->setSleepThreshold(0.0f);
        PxArticulationLink *parent = articulation_->createLink(nullptr, PxTransform(PxIdentity));
        parent->setMass(1.0f);
        PxVec3 parent_centre(0.0f);
        for (const Body &body : bodies_) {
            PxArticulationLink *link = articulation_->createLink(parent, PxTransform(body.centre));
            set_up(link, body);
            auto *joint = static_cast<PxArticulationJointReducedCoordinate *>(link->getInboundJoint());
            joint->setJointType(body.hinged ? PxArticulationJointType::eREVOLUTE : PxArticulationJointType::eFIX);
            if (body.hinged) {
                joint->setMotion(PxArticulationAxis::eTWIST, PxArticulationMotion::eFREE);
            }
            joint->setParentPose(frame(body.joint, parent_centre));
            joint->setChildPose(frame(body.joint, body.centre));
            joint->setFrictionCoefficient(0.0f);
            joint->setMaxJointVelocity(1e4f);
            parent = link;
            parent_centre = body.centre;
        }
        scene_->addArticulation(*articulation_);
    }

    void add_joints(int iterations)
    {
        PxRigidDynamic *parent = nullptr;
        PxVec3 parent_centre(0.0f);
        for (const Body &body : bodies_) {
            PxRigidDynamic *actor = physics->createRigidDynamic(PxTransform(body.centre));
            set_up(actor, body);
            actor->setSolverIterationCounts(iterations, 1);
            actor->setSleepThreshold(0.0f);
            scene_->addActor(*actor);
            PxD6Joint *joint = PxD6JointCreate(
                *physics, parent, frame(body.joint, parent_centre), actor, frame(body.joint, body.centre));
            if (body.hinged) {
                joint->setMotion(PxD6Axis::eTWIST, PxD6Motion::eFREE);
            }
            joints_.push_back(joint);
            parent = actor;
            parent_centre = body.centre;
        }
    }

    std::vector<Body> bodies_;
    double start_energy_ = 0.0;
    PxVec3 loop_point_{0.0f};
    bool is_loop_ = false;
    PxDefaultCpuDispatcher *dispatcher_ = nullptr;
    PxScene *scene_ = nullptr;
    PxArticulationReducedCoordinate *articulation_ = nullptr;
    std::vector<PxRigidBody *> actors_;
    std::vector<PxJoint *> joints_;
};

// A level bar between two points of the X axis, connected at its left end.
Body bar(float mass, float left, float right, bool hinged)
{
    return {mass, PxVec3(right - left, 0.04f, 0.03f), PxVec3(0.5f * (left + right), 0.0f, 0.0f), PxVec3(left, 0.0f, 0.0f), hinged};
}

Body payload(float mass, float x)
{
    return {mass, PxVec3(0.1f, 0.1f, 0.1f), PxVec3(x, 0.0f, 0.0f), PxVec3(x, 0.0f, 0.0f), false};
}

// Six 1 kg links of 0.2 m with a payload at the end.
constexpr float REACH = 1.2f;

std::vector<Body> robot_arm(float payload_mass, bool hinged)
{
    std::vector<Body> bodies;
    for (int i = 0; i < 6; i++) {
        bodies.push_back(bar(1.0f, 0.2f * i, 0.2f * (i + 1), hinged));
    }
    bodies.push_back(payload(payload_mass, REACH));
    return bodies;
}

void compare_stiffness()
{
    printf("\n### Six links and a payload, all welded together: largest sag of the payload within 2 s, mm\n\n");
    printf("| Variant | 1 kg, 1 ms | 10 kg, 1 ms | 50 kg, 1 ms | 1 kg, 20 ms | 10 kg, 20 ms |\n|---|---|---|---|---|---|\n");
    constexpr struct {
        float payload;
        float time_step;
    } CASES[] = {{1.0f, 0.001f}, {10.0f, 0.001f}, {50.0f, 0.001f}, {1.0f, 0.02f}, {10.0f, 0.02f}};
    for (const Variant &variant : VARIANTS) {
        printf("| %s", variant.name);
        for (const auto &test : CASES) {
            const std::vector<Body> bodies = robot_arm(test.payload, false);
            Mechanism arm(variant, bodies);
            float sag = 0.0f;
            for (int i = 0; i < std::lround(2.0f / test.time_step); i++) {
                arm.step(test.time_step);
                sag = std::max(sag, -arm.moved(6, bodies[6].centre).y);
            }
            printf(" | %.*f", sag < 0.01f ? 1 : 0, 1000.0f * sag);
        }
        printf(" |\n");
    }
}

// Runs a mechanism for 10 s and prints its largest gap in µm and its largest energy error in percent of its largest kinetic energy.
void print_motion(Mechanism &mechanism)
{
    float gap = 0.0f;
    double error = 0.0;
    double swing = 0.0;
    for (int i = 0; i < 10000; i++) {
        mechanism.step(0.001f);
        gap = std::max(gap, mechanism.largest_gap());
        error = std::max(error, mechanism.energy_error());
        swing = std::max(swing, mechanism.kinetic_energy());
    }
    printf(" | %.1f | %.1f", 1e6f * gap, 100.0 * error / swing);
}

void compare_swing()
{
    printf("\n### Free swing of the V0.1 arm from level, 10 s at 1 ms\n\n");
    printf("| Variant | 2 kg: gap, µm | energy error, %% | 50 kg: gap, µm | energy error, %% |\n|---|---|---|---|---|\n");
    for (const Variant &variant : VARIANTS) {
        printf("| %s", variant.name);
        for (const float mass : {2.0f, 50.0f}) {
            Mechanism arm(variant, {bar(1.0f, 0.0f, 0.5f, true), payload(mass, 0.5f)});
            print_motion(arm);
        }
        printf(" |\n");
    }
}

// The skeleton of parallel grippers and leg mechanisms. The crank can turn all the way round.
void compare_loop()
{
    const PxVec3 crank_end(0.06f, 0.08f, 0.0f);
    const PxVec3 rocker_end(0.34f, 0.20f, 0.0f);
    const PxVec3 rocker_pivot(0.30f, 0.0f, 0.0f);
    const std::vector<Body> bodies = {
        {0.2f, PxVec3(0.10f, 0.02f, 0.02f), crank_end * 0.5f, PxVec3(0.0f), true},
        {0.5f, PxVec3(0.30f, 0.02f, 0.02f), (crank_end + rocker_end) * 0.5f, crank_end, true},
        {0.4f, PxVec3(0.20f, 0.02f, 0.02f), (rocker_end + rocker_pivot) * 0.5f, rocker_end, true}};

    printf("\n### Closed loop: four-bar linkage falling freely, 10 s at 1 ms\n\n");
    printf("| Variant | gap, µm | energy error, %% |\n|---|---|---|\n");
    for (const Variant &variant : VARIANTS) {
        printf("| %s", variant.name);
        Mechanism linkage(variant, bodies);
        linkage.close_loop(rocker_pivot);
        print_motion(linkage);
        printf(" |\n");
    }
}

void compare_cost()
{
    printf("\n### Time per step, six hinged links and a welded payload\n\n| Variant | µs |\n|---|---|\n");
    for (const Variant &variant : VARIANTS) {
        Mechanism arm(variant, robot_arm(10.0f, true));
        constexpr int STEPS = 50000;
        const auto start = std::chrono::steady_clock::now();
        for (int i = 0; i < STEPS; i++) {
            arm.step(0.001f);
        }
        const std::chrono::duration<double, std::micro> elapsed = std::chrono::steady_clock::now() - start;
        printf("| %s | %.1f |\n", variant.name, elapsed.count() / STEPS);
    }
}

} // namespace

int main()
{
    foundation = PxCreateFoundation(PX_PHYSICS_VERSION, allocator, error_callback);
    physics = PxCreatePhysics(PX_PHYSICS_VERSION, *foundation, PxTolerancesScale());
    PxInitExtensions(*physics, nullptr);
    compare_stiffness();
    compare_swing();
    compare_loop();
    compare_cost();
    PxCloseExtensions();
    physics->release();
    foundation->release();
}
