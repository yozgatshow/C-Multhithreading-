// The V0.1 test rig in PhysX 4.1, outside Unity.
//
// Unity 6 simulates ArticulationBody with the reduced-coordinate articulations of PhysX 4. This library builds the same
// body tree with the same settings as ArticulationJointPlant.cs, so the C# motor, controller and experiment code can run
// against that solver on a machine without a Unity licence. It checks the solver and the modelling choices, not Unity itself.
//
// Frame: hinge axis +Z through the origin, arm along +X at angle zero, gravity along -Y, positive angles lift the arm.
#include <PxPhysicsAPI.h>

using namespace physx;

extern "C" {

struct BodyDescription {
    float mass;
    float centre_x; // centre of mass on the arm axis, measured from the body origin
    float inertia_x;
    float inertia_y;
    float inertia_z;
};

struct RigDescription {
    BodyDescription arm;
    BodyDescription payload;
    float payload_x;
    float gravity;
    int position_iterations;
    int velocity_iterations;
};

} // extern "C"

namespace {

PxDefaultAllocator allocator;
PxDefaultErrorCallback error_callback;
PxFoundation *foundation;
PxPhysics *physics;
int rig_count;

struct Rig {
    PxDefaultCpuDispatcher *dispatcher;
    PxScene *scene;
    PxArticulationReducedCoordinate *articulation;
    PxArticulationLink *base;
    PxArticulationLink *arm;
    PxArticulationCache *cache;
};

PxArticulationLink *add_link(PxArticulationReducedCoordinate *articulation, PxArticulationLink *parent, float x,
                             const BodyDescription &body)
{
    PxArticulationLink *link = articulation->createLink(parent, PxTransform(PxVec3(x, 0.0f, 0.0f)));
    link->setMass(body.mass);
    link->setCMassLocalPose(PxTransform(PxVec3(body.centre_x, 0.0f, 0.0f)));
    link->setMassSpaceInertiaTensor(PxVec3(body.inertia_x, body.inertia_y, body.inertia_z));
    link->setLinearDamping(0.0f);
    link->setAngularDamping(0.0f);
    link->setMaxAngularVelocity(1e4f);
    return link;
}

PxArticulationJointReducedCoordinate *inbound_joint(PxArticulationLink *link)
{
    return static_cast<PxArticulationJointReducedCoordinate *>(link->getInboundJoint());
}

} // namespace

extern "C" {

void *titan_rig_create(const RigDescription *description)
{
    if (rig_count++ == 0) {
        foundation = PxCreateFoundation(PX_PHYSICS_VERSION, allocator, error_callback);
        physics = PxCreatePhysics(PX_PHYSICS_VERSION, *foundation, PxTolerancesScale());
    }

    Rig *rig = new Rig();
    rig->dispatcher = PxDefaultCpuDispatcherCreate(0);
    PxSceneDesc scene(physics->getTolerancesScale());
    scene.gravity = PxVec3(0.0f, -description->gravity, 0.0f);
    scene.cpuDispatcher = rig->dispatcher;
    scene.filterShader = PxDefaultSimulationFilterShader;
    scene.solverType = PxSolverType::ePGS; // Unity's default, "Projected Gauss Seidel"
    rig->scene = physics->createScene(scene);

    rig->articulation = physics->createArticulationReducedCoordinate();
    rig->articulation->setArticulationFlag(PxArticulationFlag::eFIX_BASE, true);
    rig->articulation->setSolverIterationCounts(description->position_iterations, description->velocity_iterations);
    rig->articulation->setSleepThreshold(0.0f);

    const BodyDescription base = {1.0f, 0.0f, 1.0f, 1.0f, 1.0f};
    rig->base = add_link(rig->articulation, nullptr, 0.0f, base);
    rig->arm = add_link(rig->articulation, rig->base, 0.0f, description->arm);

    // The joint axis is the X axis of the joint frames; turn it onto world Z.
    const PxTransform frame(PxVec3(0.0f), PxShortestRotation(PxVec3(1.0f, 0.0f, 0.0f), PxVec3(0.0f, 0.0f, 1.0f)));
    PxArticulationJointReducedCoordinate *hinge = inbound_joint(rig->arm);
    hinge->setJointType(PxArticulationJointType::eREVOLUTE);
    hinge->setMotion(PxArticulationAxis::eTWIST, PxArticulationMotion::eFREE);
    hinge->setParentPose(frame);
    hinge->setChildPose(frame);
    hinge->setFrictionCoefficient(0.0f);
    hinge->setMaxJointVelocity(1e4f);

    if (description->payload.mass > 0.0f) {
        PxArticulationLink *payload = add_link(rig->articulation, rig->arm, description->payload_x, description->payload);
        PxArticulationJointReducedCoordinate *mount = inbound_joint(payload);
        mount->setJointType(PxArticulationJointType::eFIX);
        mount->setParentPose(PxTransform(PxVec3(description->payload_x, 0.0f, 0.0f)));
        mount->setChildPose(PxTransform(PxIdentity));
        mount->setFrictionCoefficient(0.0f);
    }

    rig->scene->addArticulation(*rig->articulation);
    rig->cache = rig->articulation->createCache();
    return rig;
}

void titan_rig_destroy(void *handle)
{
    Rig *rig = static_cast<Rig *>(handle);
    rig->articulation->releaseCache(*rig->cache);
    rig->articulation->release();
    rig->scene->release();
    rig->dispatcher->release();
    delete rig;
    if (--rig_count == 0) {
        physics->release();
        foundation->release();
    }
}

void titan_rig_set_state(void *handle, float angle, float velocity)
{
    Rig *rig = static_cast<Rig *>(handle);
    rig->articulation->zeroCache(*rig->cache);
    rig->cache->jointPosition[0] = angle;
    rig->cache->jointVelocity[0] = velocity;
    rig->articulation->applyCache(*rig->cache, PxArticulationCache::ePOSITION | PxArticulationCache::eVELOCITY);
}

void titan_rig_step(void *handle, float torque, float time_step)
{
    Rig *rig = static_cast<Rig *>(handle);
    // An actuator inside the joint pushes both neighbours: action on the arm, reaction on the base.
    rig->arm->addTorque(PxVec3(0.0f, 0.0f, torque));
    rig->base->addTorque(PxVec3(0.0f, 0.0f, -torque));
    rig->scene->simulate(time_step);
    rig->scene->fetchResults(true);
}

void titan_rig_get_state(void *handle, float *angle, float *velocity)
{
    Rig *rig = static_cast<Rig *>(handle);
    rig->articulation->copyInternalStateToCache(*rig->cache, PxArticulationCache::ePOSITION | PxArticulationCache::eVELOCITY);
    *angle = rig->cache->jointPosition[0];
    *velocity = rig->cache->jointVelocity[0];
}

} // extern "C"
