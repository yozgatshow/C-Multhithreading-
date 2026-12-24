#include "joint_controller.h"

#include <math.h>
#include <string.h>

#define PI_F 3.14159265358979f

/* Tracking observer with both poles at 250 rad/s: p = exp(-250 * 0.001), gains 1 - p^2 and (1 - p)^2 / T. */
#define OBSERVER_POLE 0.778800783f
#define OBSERVER_ANGLE_GAIN (1.0f - OBSERVER_POLE * OBSERVER_POLE)
#define OBSERVER_SPEED_GAIN ((1.0f - OBSERVER_POLE) * (1.0f - OBSERVER_POLE) / JC_PERIOD_S)

#define MAX_DUTY 0.98f
#define CURRENT_TRIM_GAIN 0.3f
#define CURRENT_TRIM_LIMIT 0.25f
#define SPEED_REFERENCE_MARGIN 1.25f
#define MIN_BUS_VOLTAGE 12.0f
#define OVER_CURRENT_FACTOR 1.3f
#define STALL_ERROR 0.0872665f      /* 5 deg */
#define AT_TARGET_ERROR 0.00872665f /* 0.5 deg */
#define STALL_TIME 0.25f
#define RECOVERY_TIME 1.0f
#define FAULT_SAMPLES 3u

static float minf(float a, float b)
{
    return a < b ? a : b;
}

static float maxf(float a, float b)
{
    return a > b ? a : b;
}

static float clampf(float value, float limit)
{
    return value > limit ? limit : value < -limit ? -limit : value;
}

static float wrap_to_pi(float angle)
{
    while (angle > PI_F) {
        angle -= 2.0f * PI_F;
    }
    while (angle < -PI_F) {
        angle += 2.0f * PI_F;
    }
    return angle;
}

static bool is_positive(float value)
{
    return isfinite(value) && value > 0.0f;
}

void jc_init(joint_controller_t *jc)
{
    memset(jc, 0, sizeof(*jc));
}

bool jc_configure(joint_controller_t *jc, const jc_config_t *config)
{
    if (!is_positive(config->inertia) || !is_positive(config->torque_per_amp) || !is_positive(config->back_emf)
        || !is_positive(config->resistance) || !is_positive(config->max_current)
        || !is_positive(config->max_acceleration) || !is_positive(config->bandwidth)
        || !isfinite(config->max_temperature)) {
        return false;
    }
    jc->config = *config;
    jc->configured = true;
    return true;
}

bool jc_set_target(joint_controller_t *jc, jc_mode_t mode, float angle, float speed)
{
    if (!isfinite(angle) || !isfinite(speed)) {
        return false;
    }
    if (mode == JC_MODE_POSITION && speed <= 0.0f) {
        return false;
    }
    if (mode != JC_MODE_POSITION && mode != JC_MODE_VELOCITY) {
        return false;
    }
    jc->mode = mode;
    jc->target_angle = angle;
    jc->target_speed = speed;
    return true;
}

void jc_set_enabled(joint_controller_t *jc, bool enabled)
{
    jc->enabled = enabled;
}

void jc_raise_fault(joint_controller_t *jc, uint8_t fault)
{
    jc->faults |= fault;
}

void jc_clear_faults(joint_controller_t *jc)
{
    jc->faults = 0;
}

uint8_t jc_status(const joint_controller_t *jc)
{
    uint8_t status = 0;
    status |= jc->configured ? JC_STATUS_CONFIGURED : 0;
    status |= jc->enabled && jc->faults == 0 ? JC_STATUS_ENABLED : 0;
    status |= jc->torque_limited ? JC_STATUS_TORQUE_LIMITED : 0;
    status |= jc->stalled ? JC_STATUS_STALLED : 0;
    status |= jc->at_target ? JC_STATUS_AT_TARGET : 0;
    return status;
}

static void update_observer(joint_controller_t *jc, const jc_inputs_t *in)
{
    if (!in->encoder_ok) {
        return;
    }
    if (!jc->observer_primed) {
        jc->angle = in->angle;
        jc->speed = 0.0f;
        jc->observer_primed = true;
        return;
    }
    const float predicted = jc->angle + JC_PERIOD_S * jc->speed;
    const float error = wrap_to_pi(in->angle - predicted);
    jc->angle = predicted + OBSERVER_ANGLE_GAIN * error;
    jc->speed += OBSERVER_SPEED_GAIN * error;
}

static void check_faults(joint_controller_t *jc, const jc_inputs_t *in)
{
    jc->encoder_errors = in->encoder_ok ? 0u : (uint8_t)(jc->encoder_errors + 1u);
    if (jc->encoder_errors >= FAULT_SAMPLES) {
        jc->encoder_errors = FAULT_SAMPLES;
        jc->faults |= JC_FAULT_ENCODER;
    }
    if (!jc->configured) {
        return;
    }
    const bool over_current = fabsf(in->current) > OVER_CURRENT_FACTOR * jc->config.max_current;
    jc->over_current_samples = over_current ? (uint8_t)(jc->over_current_samples + 1u) : 0u;
    if (jc->over_current_samples >= FAULT_SAMPLES) {
        jc->over_current_samples = FAULT_SAMPLES;
        jc->faults |= JC_FAULT_OVER_CURRENT;
    }
    if (in->temperature > jc->config.max_temperature) {
        jc->faults |= JC_FAULT_OVER_TEMPERATURE;
    }
    if (jc->enabled && in->bus_voltage < MIN_BUS_VOLTAGE) {
        jc->faults |= JC_FAULT_UNDER_VOLTAGE;
    }
}

static void synchronise_with_joint(joint_controller_t *jc, float bus_voltage)
{
    /* Taken while the bridge is off, so neither the load nor the ripple of the motor disturbs it. */
    jc->supply_voltage = bus_voltage;
    jc->profile_angle = jc->angle;
    jc->profile_speed = jc->speed;
    jc->integral = 0.0f;
    jc->current_reference = 0.0f;
    jc->voltage_trim = 0.0f;
    jc->stall_level = 0.0f;
    jc->torque_limited = false;
    jc->stalled = false;
    jc->at_target = false;
}

/* The speed at which the supply can still push the full current through the winding. A faster profile would leave the joint behind,
 * and that looks like a load that is too heavy. At least half of the voltage goes to speed, whatever the winding needs. */
static float highest_profile_speed(const joint_controller_t *jc)
{
    const float supply = MAX_DUTY * jc->supply_voltage;
    return maxf(supply - jc->config.resistance * jc->config.max_current, 0.5f * supply) / jc->config.back_emf;
}

/* Trapezoidal profile. Returns the acceleration used as feed-forward. */
static float advance_profile(joint_controller_t *jc)
{
    const float step = jc->config.max_acceleration * JC_PERIOD_S;
    float desired = clampf(jc->target_speed, highest_profile_speed(jc));
    if (jc->mode == JC_MODE_POSITION) {
        const float remaining = jc->target_angle - jc->profile_angle;
        const float distance = fabsf(remaining);
        if (distance <= step * JC_PERIOD_S && fabsf(jc->profile_speed) <= 2.0f * step) {
            jc->profile_angle = jc->target_angle;
            jc->profile_speed = 0.0f;
            return 0.0f;
        }
        const float stopping_speed = sqrtf(2.0f * jc->config.max_acceleration * distance);
        desired = minf(desired, stopping_speed);
        if (remaining < 0.0f) {
            desired = -desired;
        }
    }
    const float change = clampf(desired - jc->profile_speed, step);
    jc->profile_speed += change;
    jc->profile_angle += jc->profile_speed * JC_PERIOD_S;
    return change / JC_PERIOD_S;
}

/* Pole placement: Kp = 3w, Ki = w^2 on speed and w/2 on position, scaled by the inertia. */
static float run_speed_loop(joint_controller_t *jc, float profile_acceleration)
{
    const float w = jc->config.bandwidth;
    float speed_reference = jc->profile_speed;
    if (jc->mode == JC_MODE_POSITION) {
        speed_reference += 0.5f * w * (jc->profile_angle - jc->angle);
        speed_reference = clampf(speed_reference, SPEED_REFERENCE_MARGIN * jc->target_speed);
    } else {
        jc->profile_angle = jc->angle;
    }

    const float speed_error = speed_reference - jc->speed;
    const float acceleration = profile_acceleration + 3.0f * w * speed_error + jc->integral;
    const float demand = acceleration * jc->config.inertia / jc->config.torque_per_amp;
    const float limited = clampf(demand, jc->config.max_current);
    jc->torque_limited = limited != demand;

    /* Anti-windup: stop integrating while the output is limited, unless that would bring it back. */
    if (!jc->torque_limited || speed_error * demand < 0.0f) {
        jc->integral += w * w * speed_error * JC_PERIOD_S;
    }
    return limited;
}

static float run_current_loop(joint_controller_t *jc, float demand, const jc_inputs_t *in)
{
    /* The measurement belongs to the previous period, so compare it with the previous demand. */
    const float trim_step = CURRENT_TRIM_GAIN * jc->config.resistance * (jc->current_reference - in->current);
    jc->voltage_trim = clampf(jc->voltage_trim + trim_step, CURRENT_TRIM_LIMIT * in->bus_voltage);
    jc->current_reference = demand;

    const float voltage = jc->config.resistance * demand + jc->config.back_emf * jc->speed + jc->voltage_trim;
    return clampf(voltage / in->bus_voltage, MAX_DUTY);
}

static void update_motion_status(joint_controller_t *jc)
{
    if (jc->mode != JC_MODE_POSITION) {
        jc->stall_level = 0.0f;
        jc->stalled = false;
        jc->at_target = fabsf(jc->target_speed - jc->speed) < 0.05f * fabsf(jc->target_speed) + 0.02f;
        return;
    }
    /* The level fills in STALL_TIME while the joint is behind and drains in RECOVERY_TIME while it is not. The flag
     * flips only at the ends, so an overloaded arm that swings past its target stays reported as stalled. */
    const float following_error = fabsf(jc->profile_angle - jc->angle);
    jc->stall_level += following_error > STALL_ERROR ? JC_PERIOD_S / STALL_TIME : -JC_PERIOD_S / RECOVERY_TIME;
    if (jc->stall_level >= 1.0f) {
        jc->stall_level = 1.0f;
        jc->stalled = true;
    } else if (jc->stall_level <= 0.0f) {
        jc->stall_level = 0.0f;
        jc->stalled = false;
    }
    jc->at_target = jc->profile_angle == jc->target_angle && following_error < AT_TARGET_ERROR;
}

jc_output_t jc_step(joint_controller_t *jc, const jc_inputs_t *in)
{
    update_observer(jc, in);
    check_faults(jc, in);

    const bool active = jc->configured && jc->enabled && jc->faults == 0;
    if (!active || !jc->was_active) {
        /* Also runs on the first active period, so the profile always starts from the measured angle. */
        synchronise_with_joint(jc, in->bus_voltage);
    }
    jc->was_active = active;
    if (!active) {
        return (jc_output_t){.enable = false, .duty = 0.0f};
    }

    const float profile_acceleration = advance_profile(jc);
    const float demand = run_speed_loop(jc, profile_acceleration);
    const float duty = run_current_loop(jc, demand, in);
    update_motion_status(jc);
    return (jc_output_t){.enable = true, .duty = duty};
}
