/*
 * Electrical interface of the TITAN joint controller on a NUCLEO-F429ZI.
 * The analog scaling matches Assets/Titan/Simulation/Sensors/AnalogFrontEnd.cs.
 *
 *   PE9   TIM1_CH1  AF1   half-bridge A
 *   PE11  TIM1_CH2  AF1   half-bridge B
 *   PF13  GPIO out        bridge enable
 *   PA5   SPI1_SCK  AF5   encoder clock
 *   PA6   SPI1_MISO AF5   encoder data out
 *   PA7   SPI1_MOSI AF5   encoder data in
 *   PD14  GPIO out        encoder chip select
 *   PA3   ADC1_IN3        motor current
 *   PC0   ADC1_IN10       bus voltage
 *   PC3   ADC1_IN13       winding temperature
 *   PD8   USART3_TX AF7   ST-LINK virtual COM port
 *   PD9   USART3_RX AF7   ST-LINK virtual COM port
 *   PB0   green LED       bridge active
 *   PB7   blue LED        target reached
 *   PB14  red LED         fault or stall
 */
#ifndef TITAN_BOARD_CONFIG_H
#define TITAN_BOARD_CONFIG_H

#define BOARD_CORE_CLOCK_HZ 168000000u
#define BOARD_APB1_CLOCK_HZ 42000000u
#define BOARD_PWM_FREQUENCY_HZ 20000u
#define BOARD_CONTROL_RATE_HZ 1000u
#define BOARD_UART_BAUD 115200u

#define ADC_REFERENCE_VOLTS 3.3f
#define ADC_COUNTS 4096.0f

#define CURRENT_OFFSET_VOLTS 1.65f
#define CURRENT_VOLTS_PER_AMP 0.11f
#define BUS_DIVIDER_RATIO 0.1f
#define TEMPERATURE_OFFSET_VOLTS 0.5f
#define TEMPERATURE_VOLTS_PER_DEGREE 0.01f

#endif
