#include "host_protocol.h"

#include <string.h>

enum {
    WAIT_START,
    WAIT_LENGTH,
    WAIT_TYPE,
    WAIT_PAYLOAD,
    WAIT_CRC_LOW,
    WAIT_CRC_HIGH,
};

uint16_t hp_crc16(uint16_t crc, uint8_t byte)
{
    crc ^= (uint16_t)(byte << 8);
    for (int bit = 0; bit < 8; bit++) {
        crc = (crc & 0x8000u) != 0u ? (uint16_t)((crc << 1) ^ 0x1021u) : (uint16_t)(crc << 1);
    }
    return crc;
}

void hp_parser_init(hp_parser_t *parser)
{
    memset(parser, 0, sizeof(*parser));
}

bool hp_parser_push(hp_parser_t *parser, uint8_t byte)
{
    switch (parser->state) {
    case WAIT_START:
        if (byte == HP_START_BYTE) {
            parser->crc = 0xFFFFu;
            parser->index = 0;
            parser->state = WAIT_LENGTH;
        }
        return false;

    case WAIT_LENGTH:
        if (byte > HP_MAX_PAYLOAD) {
            parser->rejected_frames++;
            parser->state = WAIT_START;
            return false;
        }
        parser->frame.length = byte;
        parser->crc = hp_crc16(parser->crc, byte);
        parser->state = WAIT_TYPE;
        return false;

    case WAIT_TYPE:
        parser->frame.type = byte;
        parser->crc = hp_crc16(parser->crc, byte);
        parser->state = parser->frame.length > 0 ? WAIT_PAYLOAD : WAIT_CRC_LOW;
        return false;

    case WAIT_PAYLOAD:
        parser->frame.payload[parser->index++] = byte;
        parser->crc = hp_crc16(parser->crc, byte);
        if (parser->index == parser->frame.length) {
            parser->state = WAIT_CRC_LOW;
        }
        return false;

    case WAIT_CRC_LOW:
        parser->received_crc_low = byte;
        parser->state = WAIT_CRC_HIGH;
        return false;

    default:
        parser->state = WAIT_START;
        if (parser->crc == (uint16_t)(parser->received_crc_low | (byte << 8))) {
            return true;
        }
        parser->rejected_frames++;
        return false;
    }
}

size_t hp_encode(uint8_t type, const uint8_t *payload, uint8_t length, uint8_t *out, size_t capacity)
{
    if (length > HP_MAX_PAYLOAD || capacity < (size_t)length + HP_OVERHEAD) {
        return 0;
    }
    out[0] = HP_START_BYTE;
    out[1] = length;
    out[2] = type;
    if (length > 0) {
        memcpy(&out[3], payload, length);
    }
    uint16_t crc = 0xFFFFu;
    for (size_t i = 1; i < (size_t)length + 3u; i++) {
        crc = hp_crc16(crc, out[i]);
    }
    hp_write_u16(&out[3 + length], crc);
    return (size_t)length + HP_OVERHEAD;
}

/* Cortex-M4 and every supported host are little-endian, so memcpy is the wire format. */
float hp_read_f32(const uint8_t *data)
{
    float value;
    memcpy(&value, data, sizeof(value));
    return value;
}

uint8_t *hp_write_u16(uint8_t *out, uint16_t value)
{
    memcpy(out, &value, sizeof(value));
    return out + sizeof(value);
}

uint8_t *hp_write_u32(uint8_t *out, uint32_t value)
{
    memcpy(out, &value, sizeof(value));
    return out + sizeof(value);
}

uint8_t *hp_write_f32(uint8_t *out, float value)
{
    memcpy(out, &value, sizeof(value));
    return out + sizeof(value);
}
