/*
 * Host-side tests of the hardware-independent firmware modules.
 *
 *   test_firmware <trace file>            run all tests, including the comparison with the recorded trace
 *   test_firmware --record <trace file>   record the trace after an intended change of the control law
 *
 * The trace is also replayed by JointControllerParityTests.cs, which keeps the C# port identical to this code.
 */
#include "encoder_as5047.h"
#include "host_protocol.h"
#include "joint_controller.h"

#include <math.h>
#include <stdio.h>
#include <string.h>

static int checks, failures;

#define CHECK(condition)                                                    \
    do {                                                                    \
        checks++;                                                           \
        if (!(condition)) {                                                 \
            failures++;                                                     \
            printf("%s:%d: failed: %s\n", __FILE__, __LINE__, #condition);  \
        }                                                                   \
    } while (0)

/* The V0.1 reference arm: 0.5 m, 1 kg beam, 2 kg payload. */
#define ARM_INERTIA 0.58333333f
#define ARM_GRAVITY_TORQUE 12.2625f

typedef struct {
    float angle;
    float speed;
    float current;
    float temperature;
} plant_t;

static const jc_config_t strong_motor = {
    .inertia = ARM_INERTIA,
    .torque_per_amp = 2.0f,
    .back_emf = 2.0f,
    .resistance = 0.4f,
    .max_current = 10.0f,
    .max_acceleration = 9.0f,
    .bandwidth = 20.0f,
    .max_temperature = 120.0f,
};

/* A tenth of the speed for ten times the torque, less the losses of the gearbox. */
static const jc_config_t geared_motor = {
    .inertia = ARM_INERTIA,
    .torque_per_amp = 18.0f,
    .back_emf = 20.0f,
    .resistance = 0.4f,
    .max_current = 10.0f,
    .max_acceleration = 20.0f,
    .bandwidth = 20.0f,
    .max_temperature = 120.0f,
};

static const jc_config_t weak_motor = {
    .inertia = ARM_INERTIA,
    .torque_per_amp = 1.0f,
    .back_emf = 1.0f,
    .resistance = 0.4f,
    .max_current = 10.0f,
    .max_acceleration = 2.0f,
    .bandwidth = 20.0f,
    .max_temperature = 120.0f,
};

static jc_inputs_t sense(const plant_t *plant)
{
    /* Same quantisation as the encoder and the current channel. */
    const float count = 6.28318530717959f / 16384.0f;
    return (jc_inputs_t){
        .angle = roundf(plant->angle / count) * count,
        .encoder_ok = true,
        .current = roundf(plant->current / 0.0073f) * 0.0073f,
        .bus_voltage = 24.0f,
        .temperature = plant->temperature,
    };
}

static void move_plant(plant_t *plant, const jc_config_t *motor, jc_output_t out)
{
    float current = 0.0f;
    if (out.enable) {
        current = (out.duty * 24.0f - motor->back_emf * plant->speed) / motor->resistance;
        current = fmaxf(-motor->max_current, fminf(motor->max_current, current));
    }
    const float torque = motor->torque_per_amp * current - ARM_GRAVITY_TORQUE * cosf(plant->angle);
    plant->speed += torque / ARM_INERTIA * JC_PERIOD_S;
    plant->angle += plant->speed * JC_PERIOD_S;
    plant->current = current;
}

static float hold_for(const jc_config_t *motor, float seconds, joint_controller_t *jc)
{
    plant_t plant = {.temperature = 25.0f};
    jc_init(jc);
    CHECK(jc_configure(jc, motor));
    CHECK(jc_set_target(jc, JC_MODE_POSITION, 0.0f, 1.5f));
    jc_set_enabled(jc, true);
    float worst_error = 0.0f;
    const int steps = (int)(seconds / JC_PERIOD_S);
    for (int i = 0; i < steps; i++) {
        const jc_inputs_t in = sense(&plant);
        move_plant(&plant, motor, jc_step(jc, &in));
        if (i >= steps / 2) {
            worst_error = fmaxf(worst_error, fabsf(plant.angle));
        }
    }
    return worst_error;
}

static void test_crc_matches_the_published_check_value(void)
{
    uint16_t crc = 0xFFFFu;
    for (const char *c = "123456789"; *c != '\0'; c++) {
        crc = hp_crc16(crc, (uint8_t)*c);
    }
    CHECK(crc == 0x29B1u);
}

static bool feed(hp_parser_t *parser, const uint8_t *data, size_t length)
{
    bool complete = false;
    for (size_t i = 0; i < length; i++) {
        complete = hp_parser_push(parser, data[i]);
    }
    return complete;
}

static void test_frames_survive_the_round_trip(void)
{
    hp_parser_t parser;
    hp_parser_init(&parser);
    for (uint8_t length = 0; length <= HP_MAX_PAYLOAD; length++) {
        uint8_t payload[HP_MAX_PAYLOAD];
        for (uint8_t i = 0; i < length; i++) {
            payload[i] = (uint8_t)(i * 7u + length);
        }
        uint8_t wire[HP_MAX_FRAME];
        const size_t size = hp_encode(HP_CMD_CONFIGURE, payload, length, wire, sizeof(wire));
        CHECK(size == (size_t)length + HP_OVERHEAD);
        CHECK(feed(&parser, wire, size));
        CHECK(parser.frame.type == HP_CMD_CONFIGURE && parser.frame.length == length);
        CHECK(memcmp(parser.frame.payload, payload, length) == 0);
    }
    CHECK(parser.rejected_frames == 0);
}

static void test_damaged_frames_are_rejected_and_the_parser_recovers(void)
{
    const uint8_t payload[4] = {1, 2, 3, 4};
    uint8_t good[HP_MAX_FRAME];
    const size_t size = hp_encode(HP_CMD_SET_ENABLED, payload, 4, good, sizeof(good));
    for (size_t position = 2; position < size; position++) {
        hp_parser_t parser;
        hp_parser_init(&parser);
        uint8_t damaged[HP_MAX_FRAME];
        memcpy(damaged, good, size);
        damaged[position] ^= 0x10u;
        CHECK(!feed(&parser, damaged, size));
        CHECK(parser.rejected_frames == 1);
        CHECK(feed(&parser, good, size));
    }

    hp_parser_t parser;
    hp_parser_init(&parser);
    const uint8_t oversized[2] = {HP_START_BYTE, HP_MAX_PAYLOAD + 1u};
    CHECK(!feed(&parser, oversized, sizeof(oversized)));
    CHECK(feed(&parser, good, size));
    CHECK(hp_encode(HP_CMD_PING, payload, 4, good, 8) == 0);
}

static void test_encoder_frames(void)
{
    /* Values from the AS5047 data sheet: reading ANGLECOM is 0xFFFF on the wire, a NOP read is 0xC000. */
    CHECK(as5047_read_command(AS5047_REG_ANGLECOM) == 0xFFFFu);
    CHECK(as5047_read_command(AS5047_REG_NOP) == 0xC000u);

    float angle = 99.0f;
    CHECK(as5047_decode_angle(0x0000u, &angle) && angle == 0.0f);
    CHECK(as5047_decode_angle(0x9000u, &angle) && fabsf(angle - 1.5707963f) < 1e-6f);
    CHECK(as5047_decode_angle(0x3000u, &angle) && fabsf(angle + 1.5707963f) < 1e-6f);
    CHECK(!as5047_decode_angle(0x1000u, &angle)); /* wrong parity */
    CHECK(!as5047_decode_angle(0xC000u, &angle)); /* error flag */
    CHECK(as5047_decode_angle(0xFFFFu, &angle) == false); /* line stuck high: the error flag is set */
}

static void test_strong_motor_holds_and_weak_motor_does_not(void)
{
    joint_controller_t jc;
    CHECK(hold_for(&strong_motor, 4.0f, &jc) < 0.0087f);
    CHECK((jc_status(&jc) & JC_STATUS_AT_TARGET) != 0u);
    CHECK(fabsf(jc.current_reference * strong_motor.torque_per_amp - ARM_GRAVITY_TORQUE) < 0.3f);

    CHECK(hold_for(&weak_motor, 4.0f, &jc) > 0.5f);
    CHECK((jc_status(&jc) & JC_STATUS_STALLED) != 0u);
    CHECK((jc_status(&jc) & JC_STATUS_AT_TARGET) == 0u);
}

static void test_the_profile_never_outruns_the_supply_voltage(void)
{
    joint_controller_t jc;
    plant_t plant = {.temperature = 25.0f};
    jc_init(&jc);
    CHECK(jc_configure(&jc, &geared_motor));
    CHECK(jc_set_target(&jc, JC_MODE_POSITION, 0.8f, 3.0f)); /* the motor reaches 1.2 rad/s without load */
    jc_set_enabled(&jc, true);
    bool stalled = false;
    float highest_angle = 0.0f;
    for (int i = 0; i < 1500; i++) {
        const jc_inputs_t in = sense(&plant);
        move_plant(&plant, &geared_motor, jc_step(&jc, &in));
        stalled |= (jc_status(&jc) & JC_STATUS_STALLED) != 0u;
        highest_angle = fmaxf(highest_angle, plant.angle);
    }
    CHECK(!stalled);
    CHECK((jc_status(&jc) & JC_STATUS_AT_TARGET) != 0u);
    CHECK(highest_angle < 0.8f + 0.0175f); /* 1 degree; a profile that runs ahead overshoots by 11 */
}

static void test_bad_commands_change_nothing(void)
{
    joint_controller_t jc;
    jc_init(&jc);
    jc_config_t bad = strong_motor;
    bad.inertia = NAN;
    CHECK(!jc_configure(&jc, &bad));
    bad = strong_motor;
    bad.resistance = 0.0f;
    CHECK(!jc_configure(&jc, &bad));
    CHECK(jc_status(&jc) == 0u);

    CHECK(jc_configure(&jc, &strong_motor));
    CHECK(jc_set_target(&jc, JC_MODE_POSITION, 0.5f, 1.0f));
    CHECK(!jc_set_target(&jc, JC_MODE_POSITION, INFINITY, 1.0f));
    CHECK(!jc_set_target(&jc, JC_MODE_POSITION, 0.1f, 0.0f));
    CHECK(!jc_set_target(&jc, (jc_mode_t)7, 0.1f, 1.0f));
    CHECK(jc.target_angle == 0.5f && jc.target_speed == 1.0f);
}

static void test_faults_switch_the_bridge_off_until_cleared(void)
{
    joint_controller_t jc;
    jc_init(&jc);
    CHECK(jc_configure(&jc, &strong_motor));
    CHECK(jc_set_target(&jc, JC_MODE_POSITION, 0.0f, 1.0f));
    jc_set_enabled(&jc, true);
    jc_inputs_t in = {.encoder_ok = true, .bus_voltage = 24.0f, .temperature = 25.0f};
    CHECK(jc_step(&jc, &in).enable);

    in.temperature = 121.0f;
    CHECK(!jc_step(&jc, &in).enable);
    in.temperature = 25.0f;
    CHECK(!jc_step(&jc, &in).enable);
    CHECK(jc.faults == JC_FAULT_OVER_TEMPERATURE);
    jc_clear_faults(&jc);
    CHECK(jc_step(&jc, &in).enable);

    in.current = 14.0f;
    CHECK(jc_step(&jc, &in).enable);
    CHECK(jc_step(&jc, &in).enable);
    CHECK(!jc_step(&jc, &in).enable);
    CHECK(jc.faults == JC_FAULT_OVER_CURRENT);
}

#define TRACE_STEPS 2600

/* One scripted run through everything the controller does in normal use. Calls visit() for each period. */
static void run_trace(void (*visit)(int step, const jc_inputs_t *in, const jc_output_t *out, uint8_t status, void *context),
                      void *context)
{
    joint_controller_t jc;
    plant_t plant = {.angle = -0.4f, .temperature = 25.0f};
    const jc_config_t *motor = &strong_motor;
    jc_init(&jc);
    for (int step = 0; step < TRACE_STEPS; step++) {
        switch (step) {
        case 0: /* moves and arrives */
            jc_configure(&jc, motor);
            jc_set_target(&jc, JC_MODE_POSITION, 0.3f, 1.5f);
            jc_set_enabled(&jc, true);
            break;
        case 800:
            jc_set_target(&jc, JC_MODE_VELOCITY, 0.0f, -2.0f);
            break;
        case 1000: /* overheats and drops the arm */
            plant.temperature = 130.0f;
            break;
        case 1020: /* asks for more speed than the supply allows */
            plant.temperature = 25.0f;
            motor = &geared_motor;
            jc_configure(&jc, motor);
            jc_clear_faults(&jc);
            jc_set_target(&jc, JC_MODE_POSITION, 0.4f, 3.0f);
            break;
        case 1400: /* gives way under the load */
            motor = &weak_motor;
            jc_configure(&jc, motor);
            break;
        default:
            break;
        }
        const jc_inputs_t in = sense(&plant);
        const jc_output_t out = jc_step(&jc, &in);
        visit(step, &in, &out, jc_status(&jc), context);
        move_plant(&plant, motor, out);
    }
}

static void write_row(int step, const jc_inputs_t *in, const jc_output_t *out, uint8_t status, void *context)
{
    fprintf((FILE *)context, "%d,%.9g,%.9g,%.9g,%.9g,%d,%.9g,%u\n", step, (double)in->angle, (double)in->current,
            (double)in->bus_voltage, (double)in->temperature, out->enable ? 1 : 0, (double)out->duty, status);
}

static void compare_row(int step, const jc_inputs_t *in, const jc_output_t *out, uint8_t status, void *context)
{
    int row, enable;
    unsigned recorded_status;
    float angle, current, bus_voltage, temperature, duty;
    const int fields = fscanf((FILE *)context, "%d,%f,%f,%f,%f,%d,%f,%u\n", &row, &angle, &current, &bus_voltage,
                              &temperature, &enable, &duty, &recorded_status);
    if (fields != 8 || row != step || fabsf(angle - in->angle) > 1e-5f || enable != (out->enable ? 1 : 0)
        || fabsf(duty - out->duty) > 1e-4f || recorded_status != status) {
        CHECK(!"the recorded trace differs: run 'make record-trace' if the change of the control law is intended");
    }
}

static void test_recorded_trace(const char *path)
{
    FILE *file = fopen(path, "r");
    CHECK(file != NULL);
    if (file == NULL) {
        return;
    }
    char header[256];
    CHECK(fgets(header, sizeof(header), file) != NULL);
    run_trace(compare_row, file);
    fclose(file);
}

int main(int argc, char **argv)
{
    if (argc == 3 && strcmp(argv[1], "--record") == 0) {
        FILE *file = fopen(argv[2], "w");
        if (file == NULL) {
            perror(argv[2]);
            return 1;
        }
        fprintf(file, "step,angle_rad,current_A,bus_V,temperature_C,enable,duty,status\n");
        run_trace(write_row, file);
        return fclose(file) == 0 ? 0 : 1;
    }

    test_crc_matches_the_published_check_value();
    test_frames_survive_the_round_trip();
    test_damaged_frames_are_rejected_and_the_parser_recovers();
    test_encoder_frames();
    test_strong_motor_holds_and_weak_motor_does_not();
    test_the_profile_never_outruns_the_supply_voltage();
    test_bad_commands_change_nothing();
    test_faults_switch_the_bridge_off_until_cleared();
    if (argc == 2) {
        test_recorded_trace(argv[1]);
    }
    printf("%d checks, %d failures\n", checks, failures);
    return failures == 0 ? 0 : 1;
}
