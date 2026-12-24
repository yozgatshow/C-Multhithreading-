/*
 * Serial protocol between the joint controller and its host (TITAN or a real PC).
 *
 *   0xA5 | payload length | type | payload ... | CRC-16 low | CRC-16 high
 *
 * All values are little-endian, floats are IEEE-754 single precision. The CRC is CRC-16/CCITT-FALSE
 * (polynomial 0x1021, start 0xFFFF) over length, type and payload.
 * Counterpart: Assets/Titan/Emulation/Serial/McuProtocol.cs.
 */
#ifndef TITAN_HOST_PROTOCOL_H
#define TITAN_HOST_PROTOCOL_H

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

#define HP_PROTOCOL_VERSION 1u
#define HP_START_BYTE 0xA5u
#define HP_MAX_PAYLOAD 64u
#define HP_OVERHEAD 5u
#define HP_MAX_FRAME (HP_MAX_PAYLOAD + HP_OVERHEAD)

typedef enum {
    HP_CMD_PING = 0x01,
    HP_CMD_CONFIGURE = 0x10,    /* 8 x f32, order of jc_config_t */
    HP_CMD_SET_TARGET = 0x11,   /* u8 mode, f32 angle, f32 speed */
    HP_CMD_SET_ENABLED = 0x12,  /* u8 */
    HP_CMD_CLEAR_FAULTS = 0x13,
    HP_MSG_HELLO = 0x81,        /* u16 protocol version, u16 control rate, u32 core clock, char[] name */
    HP_MSG_TELEMETRY = 0x90,    /* see telemetry_encode() in main.c */
    HP_MSG_ACK = 0x91,          /* u8 command, u8 result */
} hp_type_t;

typedef enum {
    HP_ACK_OK = 0,
    HP_ACK_BAD_LENGTH = 1,
    HP_ACK_BAD_VALUE = 2,
    HP_ACK_UNKNOWN = 3,
} hp_ack_t;

typedef struct {
    uint8_t type;
    uint8_t length;
    uint8_t payload[HP_MAX_PAYLOAD];
} hp_frame_t;

typedef struct {
    uint8_t state;
    uint8_t index;
    uint16_t crc;
    uint8_t received_crc_low;
    hp_frame_t frame;
    uint32_t rejected_frames;
} hp_parser_t;

uint16_t hp_crc16(uint16_t crc, uint8_t byte);

void hp_parser_init(hp_parser_t *parser);

/* Feeds one received byte. Returns true when parser->frame holds a complete, valid frame. */
bool hp_parser_push(hp_parser_t *parser, uint8_t byte);

/* Writes a frame into out (at least length + HP_OVERHEAD bytes) and returns its size, or 0 if it does not fit. */
size_t hp_encode(uint8_t type, const uint8_t *payload, uint8_t length, uint8_t *out, size_t capacity);

float hp_read_f32(const uint8_t *data);
uint8_t *hp_write_u16(uint8_t *out, uint16_t value);
uint8_t *hp_write_u32(uint8_t *out, uint32_t value);
uint8_t *hp_write_f32(uint8_t *out, float value);

#endif
