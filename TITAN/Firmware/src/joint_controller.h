/*
 * Cascaded joint controller: motion profile -> position P -> velocity PI -> current -> voltage.
 * Pure computation, no hardware access, so it is unit-tested on the host (see tests/).
 * Assets/Titan/Simulation/Control/JointControlLaw.cs is a line-by-line port: change both together.
 */
#ifndef TITAN_JOINT_CONTROLLER_H
#define TITAN_JOINT_CONTROLLER_H

#include <stdbool.h>
#include <stdint.h>

#define JC_PERIOD_S 0.001f

/* Bit values match JointStatusFlags and JointFaults in JointControllerStatus.cs. */
enum {
    JC_STATUS_CONFIGURED = 1u << 0,
    JC_STATUS_ENABLED = 1u << 1,
    JC_STATUS_TORQUE_LIMITED = 1u << 2,
    JC_STATUS_STALLED = 1u << 3,
    JC_STATUS_AT_TARGET = 1u << 4,
};

enum {
    JC_FAULT_ENCODER = 1u << 0,
    JC_FAULT_OVER_TEMPERATURE = 1u << 1,
    JC_FAULT_OVER_CURRENT = 1u << 2,
    JC_FAULT_UNDER_VOLTAGE = 1u << 3,
    JC_FAULT_HOST_TIMEOUT = 1u << 4,
};

typedef enum {
    JC_MODE_POSITION = 0,
    JC_MODE_VELOCITY = 1,
} jc_mode_t;

/* Hardware description, all values referred to the joint side of the gearbox. */
typedef struct {
    float inertia;          /* kg m^2 */
    float torque_per_amp;   /* N m / A */
    float back_emf;         /* V s / rad */
    float resistance;       /* ohm */
    float max_current;      /* A */
    float max_acceleration; /* rad / s^2, motion profile */
    float bandwidth;        /* rad / s, closed-loop design */
    float max_temperature;  /* degC */
} jc_config_t;

typedef struct {
    float angle; /* rad, -pi..pi */
    bool encoder_ok;
    float current;     /* A */
    float bus_voltage; /* V */
    float temperature; /* degC */
} jc_inputs_t;

typedef struct {
    bool enable;
    float duty; /* -1..1 */
} jc_output_t;

typedef struct {
    jc_config_t config;
    jc_mode_t mode;
    float target_angle;
    float target_speed;

    bool configured;
    bool enabled;
    bool was_active;
    bool observer_primed;
    bool torque_limited;
    bool stalled;
    bool at_target;

    float angle;
    float speed;
    float profile_angle;
    float profile_speed;
    float integral;
    float current_reference;
    float voltage_trim;
    float supply_voltage;
    float stall_level;

    uint8_t encoder_errors;
    uint8_t over_current_samples;
    uint8_t faults;
} joint_controller_t;

void jc_init(joint_controller_t *jc);

/* Returns false and keeps the old configuration if a value is not physical. */
bool jc_configure(joint_controller_t *jc, const jc_config_t *config);

/* Returns false and keeps the old target if a value is not usable. */
bool jc_set_target(joint_controller_t *jc, jc_mode_t mode, float angle, float speed);

void jc_set_enabled(joint_controller_t *jc, bool enabled);
void jc_raise_fault(joint_controller_t *jc, uint8_t fault);
void jc_clear_faults(joint_controller_t *jc);
uint8_t jc_status(const joint_controller_t *jc);

/* Runs one control period of JC_PERIOD_S. */
jc_output_t jc_step(joint_controller_t *jc, const jc_inputs_t *in);

#endif
