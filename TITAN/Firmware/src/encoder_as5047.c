#include "encoder_as5047.h"

#define READ_FLAG 0x4000u
#define ERROR_FLAG 0x4000u
#define PARITY_BIT 0x8000u
#define DATA_MASK 0x3FFFu
#define RADIANS_PER_COUNT (6.28318530717959f / (float)AS5047_COUNTS_PER_TURN)

static bool has_odd_ones(uint16_t value)
{
    value ^= (uint16_t)(value >> 8);
    value ^= (uint16_t)(value >> 4);
    value ^= (uint16_t)(value >> 2);
    value ^= (uint16_t)(value >> 1);
    return (value & 1u) != 0u;
}

uint16_t as5047_read_command(uint16_t address)
{
    const uint16_t command = (uint16_t)(READ_FLAG | (address & DATA_MASK));
    return has_odd_ones(command) ? (uint16_t)(command | PARITY_BIT) : command;
}

bool as5047_decode_angle(uint16_t response, float *angle)
{
    if (has_odd_ones(response) || (response & ERROR_FLAG) != 0u) {
        return false;
    }
    int32_t code = response & DATA_MASK;
    if (code >= AS5047_COUNTS_PER_TURN / 2) {
        code -= AS5047_COUNTS_PER_TURN;
    }
    *angle = (float)code * RADIANS_PER_COUNT;
    return true;
}
