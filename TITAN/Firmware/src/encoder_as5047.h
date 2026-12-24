/* AS5047 class 14-bit magnetic encoder: frame format only, the SPI transfer lives in board.c. */
#ifndef TITAN_ENCODER_AS5047_H
#define TITAN_ENCODER_AS5047_H

#include <stdbool.h>
#include <stdint.h>

#define AS5047_REG_NOP 0x0000u
#define AS5047_REG_ANGLECOM 0x3FFFu
#define AS5047_COUNTS_PER_TURN 16384

/* Builds a read command: even parity in bit 15, read flag in bit 14, address below. */
uint16_t as5047_read_command(uint16_t address);

/* Checks parity and the error flag of a response and converts it to an angle in -pi..pi. */
bool as5047_decode_angle(uint16_t response, float *angle);

#endif
