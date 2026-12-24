# TITAN joint controller firmware for the STM32F429ZI (NUCLEO-F429ZI).
#
#   make           build build/titan_joint_f429zi.elf
#   make install   build and copy the image to the folder Unity ships with the game
#   make test      test the hardware-independent modules on this computer

CROSS   ?= arm-none-eabi-
BUILD   := build
TARGET  := $(BUILD)/titan_joint_f429zi
INSTALL := ../Assets/StreamingAssets/TitanEmulation
TRACE   := ../Assets/Titan/Tests/EditMode/Data/joint_controller_trace.csv

SOURCES := $(wildcard src/*.c)
OBJECTS := $(SOURCES:src/%.c=$(BUILD)/%.o)

ARCH     := -mcpu=cortex-m4 -mthumb -mfpu=fpv4-sp-d16 -mfloat-abi=hard
WARNINGS := -Wall -Wextra -Werror -Wdouble-promotion -Wconversion -Wshadow
# The prefix map keeps build paths out of the image, so every machine produces the same file.
CFLAGS   := $(ARCH) $(WARNINGS) -std=gnu11 -O2 -g3 -ffunction-sections -fdata-sections -fno-math-errno \
            -ffile-prefix-map=$(CURDIR)=. -MMD -MP
LDFLAGS  := $(ARCH) -T linker/stm32f429zi.ld -nostdlib \
            -Wl,--gc-sections -Wl,-Map=$(TARGET).map -Wl,--no-warn-rwx-segments

.PHONY: all install test record-trace clean

all: $(TARGET).elf

$(TARGET).elf: $(OBJECTS) linker/stm32f429zi.ld
	$(CROSS)gcc $(LDFLAGS) $(OBJECTS) -lgcc -o $@
	$(CROSS)size $@

# startup.c defines memcpy and memset. The compiler must not turn their loops into calls of themselves.
$(BUILD)/startup.o: CFLAGS += -fno-tree-loop-distribute-patterns

$(BUILD)/%.o: src/%.c Makefile | $(BUILD)
	$(CROSS)gcc $(CFLAGS) -c $< -o $@

$(BUILD):
	mkdir -p $@

install: all
	mkdir -p $(INSTALL)
	$(CROSS)objcopy --strip-debug $(TARGET).elf $(INSTALL)/titan_joint_f429zi.elf

$(BUILD)/test_firmware: tests/test_firmware.c src/joint_controller.c src/host_protocol.c src/encoder_as5047.c $(wildcard src/*.h) | $(BUILD)
	$(CC) -std=gnu11 -O1 -g -Wall -Wextra -Werror -fsanitize=address,undefined -Isrc $(filter %.c,$^) -lm -o $@

test: $(BUILD)/test_firmware
	$< $(TRACE)

# Run after an intended change of the control law; JointControllerParityTests.cs then has to follow.
record-trace: $(BUILD)/test_firmware
	$< --record $(TRACE)

clean:
	rm -rf $(BUILD)

-include $(OBJECTS:.o=.d)
