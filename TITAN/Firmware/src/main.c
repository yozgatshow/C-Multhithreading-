/* TITAN joint controller application for the NUCLEO-F429ZI. */
#include "board.h"
#include "board_config.h"
#include "host_protocol.h"
#include "joint_controller.h"
#include "stm32f429.h"

#include <string.h>

#define FIRMWARE_NAME "TITAN-JOINT 0.1.0"
#define TELEMETRY_INTERVAL_TICKS 10u /* 100 Hz */
#define HOST_TIMEOUT_TICKS 500u      /* 0.5 s without a valid frame stops the motor */

typedef struct {
    uint32_t tick;
    uint8_t status;
    uint8_t faults;
    float angle;
    float speed;
    float current_reference;
    float current;
    float bus_voltage;
    float temperature;
    float duty;
    uint32_t worst_control_cycles;
} telemetry_t;

static joint_controller_t controller;
static hp_parser_t parser;

/* Shared with the control interrupt; main() copies them with interrupts disabled. */
static telemetry_t telemetry;
static volatile bool telemetry_due;
static volatile uint32_t tick;
static volatile uint32_t last_host_tick;

/* The control period in progress. Only used in interrupt context. */
static jc_inputs_t in;
static uint32_t period_start;
static bool update_pending;

void control_sample(void)
{
    if (update_pending) {
        /* The converter did not finish. Without this the last duty would stay on the motor. */
        board_release_bridge();
    }
    update_pending = true;
    period_start = board_cycles();
    in.encoder_ok = board_read_encoder(&in.angle);
}

void control_update(const board_analog_t *analog)
{
    static uint32_t worst_cycles;
    update_pending = false;
    in.current = analog->current;
    in.bus_voltage = analog->bus_voltage;
    in.temperature = analog->temperature;

    if (controller.enabled && tick - last_host_tick > HOST_TIMEOUT_TICKS) {
        jc_raise_fault(&controller, JC_FAULT_HOST_TIMEOUT);
    }

    const jc_output_t out = jc_step(&controller, &in);
    board_drive_bridge(out.enable, out.duty);

    const uint8_t status = jc_status(&controller);
    board_set_led(BOARD_LED_GREEN, out.enable);
    board_set_led(BOARD_LED_BLUE, (status & JC_STATUS_AT_TARGET) != 0u);
    board_set_led(BOARD_LED_RED, controller.faults != 0u || (status & JC_STATUS_STALLED) != 0u);

    const uint32_t cycles = board_cycles() - period_start;
    worst_cycles = cycles > worst_cycles ? cycles : worst_cycles;

    tick++;
    if (tick % TELEMETRY_INTERVAL_TICKS == 0u) {
        telemetry = (telemetry_t){
            .tick = tick,
            .status = status,
            .faults = controller.faults,
            .angle = controller.angle,
            .speed = controller.speed,
            .current_reference = controller.current_reference,
            .current = in.current,
            .bus_voltage = in.bus_voltage,
            .temperature = in.temperature,
            .duty = out.duty,
            .worst_control_cycles = worst_cycles,
        };
        telemetry_due = true;
        worst_cycles = 0u;
    }
}

static void send(uint8_t type, const uint8_t *payload, uint8_t length)
{
    uint8_t frame[HP_MAX_FRAME];
    const size_t size = hp_encode(type, payload, length, frame, sizeof(frame));
    /* A full transmit buffer drops the message: telemetry is periodic, and the host reports a missing acknowledgement as an error. */
    (void)board_uart_write(frame, size);
}

static void send_hello(void)
{
    uint8_t payload[8 + sizeof(FIRMWARE_NAME) - 1];
    uint8_t *p = payload;
    p = hp_write_u16(p, HP_PROTOCOL_VERSION);
    p = hp_write_u16(p, BOARD_CONTROL_RATE_HZ);
    p = hp_write_u32(p, BOARD_CORE_CLOCK_HZ);
    memcpy(p, FIRMWARE_NAME, sizeof(FIRMWARE_NAME) - 1);
    send(HP_MSG_HELLO, payload, (uint8_t)sizeof(payload));
}

static void send_telemetry(void)
{
    disable_interrupts();
    const telemetry_t t = telemetry;
    telemetry_due = false;
    enable_interrupts();

    uint8_t payload[38];
    uint8_t *p = payload;
    p = hp_write_u32(p, t.tick);
    *p++ = t.status;
    *p++ = t.faults;
    p = hp_write_f32(p, t.angle);
    p = hp_write_f32(p, t.speed);
    p = hp_write_f32(p, t.current_reference);
    p = hp_write_f32(p, t.current);
    p = hp_write_f32(p, t.bus_voltage);
    p = hp_write_f32(p, t.temperature);
    p = hp_write_f32(p, t.duty);
    p = hp_write_u16(p, (uint16_t)(t.worst_control_cycles * 10u / (BOARD_CORE_CLOCK_HZ / 1000000u))); /* 0.1 us */
    p = hp_write_u16(p, (uint16_t)parser.rejected_frames);
    send(HP_MSG_TELEMETRY, payload, (uint8_t)(p - payload));
}

static hp_ack_t configure(const hp_frame_t *frame)
{
    if (frame->length != 32u) {
        return HP_ACK_BAD_LENGTH;
    }
    const uint8_t *p = frame->payload;
    const jc_config_t config = {
        .inertia = hp_read_f32(&p[0]),
        .torque_per_amp = hp_read_f32(&p[4]),
        .back_emf = hp_read_f32(&p[8]),
        .resistance = hp_read_f32(&p[12]),
        .max_current = hp_read_f32(&p[16]),
        .max_acceleration = hp_read_f32(&p[20]),
        .bandwidth = hp_read_f32(&p[24]),
        .max_temperature = hp_read_f32(&p[28]),
    };
    return jc_configure(&controller, &config) ? HP_ACK_OK : HP_ACK_BAD_VALUE;
}

static hp_ack_t set_target(const hp_frame_t *frame)
{
    if (frame->length != 9u) {
        return HP_ACK_BAD_LENGTH;
    }
    const uint8_t *p = frame->payload;
    return jc_set_target(&controller, (jc_mode_t)p[0], hp_read_f32(&p[1]), hp_read_f32(&p[5])) ? HP_ACK_OK
                                                                                              : HP_ACK_BAD_VALUE;
}

/* Called with interrupts disabled, so the control loop never sees half of a change. */
static hp_ack_t apply_command(const hp_frame_t *frame)
{
    switch (frame->type) {
    case HP_CMD_CONFIGURE:
        return configure(frame);
    case HP_CMD_SET_TARGET:
        return set_target(frame);
    case HP_CMD_SET_ENABLED:
        if (frame->length != 1u) {
            return HP_ACK_BAD_LENGTH;
        }
        jc_set_enabled(&controller, frame->payload[0] != 0u);
        return HP_ACK_OK;
    case HP_CMD_CLEAR_FAULTS:
        jc_clear_faults(&controller);
        return HP_ACK_OK;
    default:
        return HP_ACK_UNKNOWN;
    }
}

static void handle_frame(const hp_frame_t *frame)
{
    last_host_tick = tick;
    if (frame->type == HP_CMD_PING) {
        send_hello();
        return;
    }
    disable_interrupts();
    const hp_ack_t result = apply_command(frame);
    enable_interrupts();
    const uint8_t ack[2] = {frame->type, (uint8_t)result};
    send(HP_MSG_ACK, ack, sizeof(ack));
}

int main(void)
{
    board_init();
    jc_init(&controller);
    hp_parser_init(&parser);
    send_hello();
    board_start_control_timer();
    enable_interrupts();

    for (;;) {
        uint8_t byte;
        while (board_uart_read(&byte)) {
            if (hp_parser_push(&parser, byte)) {
                handle_frame(&parser.frame);
            }
        }
        if (telemetry_due) {
            send_telemetry();
        }
        wait_for_interrupt();
    }
}
