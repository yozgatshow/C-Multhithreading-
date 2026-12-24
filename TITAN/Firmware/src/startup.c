/* Vector table and reset sequence for the STM32F429ZI. */
#include "board.h"
#include "stm32f429.h"

#include <string.h>

extern uint32_t _data_load, _data_start, _data_end, _bss_start, _bss_end, _stack_top;

int main(void);

void Reset_Handler(void) __attribute__((noreturn));
void Fault_Handler(void) __attribute__((noreturn));
void TIM6_DAC_IRQHandler(void);
void ADC_IRQHandler(void);
void USART3_IRQHandler(void);

typedef void (*vector_t)(void);

#define CORE_VECTORS 16u

/* Every entry defaults to Fault_Handler; the used interrupts replace theirs on purpose. */
#pragma GCC diagnostic push
#pragma GCC diagnostic ignored "-Woverride-init"
__attribute__((section(".isr_vector"), used)) static const vector_t vectors[CORE_VECTORS + DEVICE_IRQ_COUNT] = {
    [0] = (vector_t)&_stack_top,
    [1] = Reset_Handler,
    [2 ... CORE_VECTORS + DEVICE_IRQ_COUNT - 1] = Fault_Handler,
    [CORE_VECTORS + ADC_IRQ] = ADC_IRQHandler,
    [CORE_VECTORS + USART3_IRQ] = USART3_IRQHandler,
    [CORE_VECTORS + TIM6_DAC_IRQ] = TIM6_DAC_IRQHandler,
};
#pragma GCC diagnostic pop

/* The compiler calls these two on its own. Having them here keeps library code, and its licences, out of the image. */
void *memcpy(void *restrict target, const void *restrict source, size_t count)
{
    uint8_t *to = target;
    const uint8_t *from = source;
    while (count-- > 0) {
        *to++ = *from++;
    }
    return target;
}

void *memset(void *target, int value, size_t count)
{
    uint8_t *to = target;
    while (count-- > 0) {
        *to++ = (uint8_t)value;
    }
    return target;
}

void Reset_Handler(void)
{
    /* The compiler may use FPU registers anywhere, so switch the FPU on first. */
    SCB_CPACR |= 0xFu << 20;
    data_barrier();
    __asm volatile("isb");

    memcpy(&_data_start, &_data_load, (size_t)((uint8_t *)&_data_end - (uint8_t *)&_data_start));
    memset(&_bss_start, 0, (size_t)((uint8_t *)&_bss_end - (uint8_t *)&_bss_start));
    SCB_VTOR = (uint32_t)vectors;

    main();
    Fault_Handler();
}

/* Any unexpected exception releases the motor and stops. */
void Fault_Handler(void)
{
    disable_interrupts();
    board_release_bridge();
    for (;;) {
    }
}
