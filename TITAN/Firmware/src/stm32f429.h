/*
 * The STM32F429 registers this firmware uses, written from RM0090.
 * Offsets are checked against ST's SVD description by tests/check_registers.py.
 */
#ifndef TITAN_STM32F429_H
#define TITAN_STM32F429_H

#include <stddef.h>
#include <stdint.h>

#define REG volatile uint32_t

typedef struct {
    REG MODER, OTYPER, OSPEEDR, PUPDR, IDR, ODR, BSRR, LCKR, AFRL, AFRH;
} gpio_regs_t;

typedef struct {
    REG CR, PLLCFGR, CFGR, CIR, AHB1RSTR, AHB2RSTR, AHB3RSTR, reserved0, APB1RSTR, APB2RSTR, reserved1[2];
    REG AHB1ENR, AHB2ENR, AHB3ENR, reserved2, APB1ENR, APB2ENR;
} rcc_regs_t;

typedef struct {
    REG ACR;
} flash_regs_t;

typedef struct {
    REG CR, CSR;
} pwr_regs_t;

typedef struct {
    REG CR1, CR2, SMCR, DIER, SR, EGR, CCMR1, CCMR2, CCER, CNT, PSC, ARR, RCR, CCR1, CCR2, CCR3, CCR4, BDTR;
} tim_regs_t;

typedef struct {
    REG CR1, CR2, SR, DR;
} spi_regs_t;

typedef struct {
    REG SR, DR, BRR, CR1, CR2, CR3;
} usart_regs_t;

typedef struct {
    REG SR, CR1, CR2, SMPR1, SMPR2, JOFR1, JOFR2, JOFR3, JOFR4, HTR, LTR, SQR1, SQR2, SQR3, JSQR, JDR1, JDR2, JDR3, JDR4, DR;
} adc_regs_t;

typedef struct {
    REG CTRL, CYCCNT;
} dwt_regs_t;

#define GPIOA ((gpio_regs_t *)0x40020000u)
#define GPIOB ((gpio_regs_t *)0x40020400u)
#define GPIOC ((gpio_regs_t *)0x40020800u)
#define GPIOD ((gpio_regs_t *)0x40020C00u)
#define GPIOE ((gpio_regs_t *)0x40021000u)
#define GPIOF ((gpio_regs_t *)0x40021400u)
#define RCC ((rcc_regs_t *)0x40023800u)
#define FLASH ((flash_regs_t *)0x40023C00u)
#define PWR ((pwr_regs_t *)0x40007000u)
#define TIM1 ((tim_regs_t *)0x40010000u)
#define TIM6 ((tim_regs_t *)0x40001000u)
#define SPI1 ((spi_regs_t *)0x40013000u)
#define USART3 ((usart_regs_t *)0x40004800u)
#define ADC1 ((adc_regs_t *)0x40012000u)
#define ADC_COMMON_CCR (*(REG *)0x40012304u)

/* Cortex-M4 core peripherals (ARMv7-M architecture). */
#define SCB_VTOR (*(REG *)0xE000ED08u)
#define SCB_CPACR (*(REG *)0xE000ED88u)
#define CORE_DEMCR (*(REG *)0xE000EDFCu)
#define NVIC_ISER ((REG *)0xE000E100u)
#define NVIC_IPR ((volatile uint8_t *)0xE000E400u)
#define DWT ((dwt_regs_t *)0xE0001000u)

#define ADC_IRQ 18u
#define USART3_IRQ 39u
#define TIM6_DAC_IRQ 54u
#define DEVICE_IRQ_COUNT 91u

static inline void disable_interrupts(void)
{
    __asm volatile("cpsid i" ::: "memory");
}

static inline void enable_interrupts(void)
{
    __asm volatile("cpsie i" ::: "memory");
}

static inline void wait_for_interrupt(void)
{
    __asm volatile("wfi" ::: "memory");
}

static inline void data_barrier(void)
{
    __asm volatile("dsb" ::: "memory");
}

#endif
