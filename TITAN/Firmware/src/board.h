/* Hardware access for the joint controller. Everything that touches a register is behind these functions. */
#ifndef TITAN_BOARD_H
#define TITAN_BOARD_H

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

typedef enum {
    BOARD_LED_GREEN = 0,
    BOARD_LED_BLUE = 7,
    BOARD_LED_RED = 14,
} board_led_t;

typedef struct {
    float current;     /* A */
    float bus_voltage; /* V */
    float temperature; /* degC */
} board_analog_t;

/* Configures clocks, pins and peripherals. The bridge stays off. */
void board_init(void);

/* Starts the 1 kHz control timer. */
void board_start_control_timer(void);

/* Implemented by the application, called in interrupt context. The timer starts the analog conversions and calls
 * control_sample(); control_update() follows when the conversions are complete, about 6 us later. */
void control_sample(void);
void control_update(const board_analog_t *analog);

bool board_read_encoder(float *angle);

void board_drive_bridge(bool enable, float duty);
void board_release_bridge(void);
void board_set_led(board_led_t led, bool on);

bool board_uart_read(uint8_t *byte);

/* Queues a whole message or nothing. */
bool board_uart_write(const uint8_t *data, size_t length);

uint32_t board_cycles(void);

#endif
