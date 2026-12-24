#include "board.h"

#include "board_config.h"
#include "encoder_as5047.h"
#include "stm32f429.h"

#define GPIO_MODE_OUTPUT 1u
#define GPIO_MODE_ALTERNATE 2u
#define GPIO_MODE_ANALOG 3u
#define GPIO_SPEED_HIGH 2u
#define GPIO_PULL_UP 1u

#define PWM_PERIOD (BOARD_CORE_CLOCK_HZ / BOARD_PWM_FREQUENCY_HZ)
#define TIM_CR1_CEN (1u << 0)
#define TIM_CR1_ARPE (1u << 7)
#define TIM_SR_UIF (1u << 0)
#define TIM_EGR_UG (1u << 0)
#define TIM_DIER_UIE (1u << 0)
#define TIM_BDTR_MOE (1u << 15)

#define SPI_SR_RXNE (1u << 0)
#define SPI_SR_TXE (1u << 1)
#define SPI_SR_BSY (1u << 7)

#define ADC_SR_JEOC (1u << 2)
#define ADC_CR2_JSWSTART (1u << 22)

#define USART_SR_RXNE (1u << 5)
#define USART_SR_TXE (1u << 7)
#define USART_CR1_RE (1u << 2)
#define USART_CR1_TE (1u << 3)
#define USART_CR1_RXNEIE (1u << 5)
#define USART_CR1_TXEIE (1u << 7)
#define USART_CR1_UE (1u << 13)

#define ENCODER_CS_PIN 14u
#define BRIDGE_ENABLE_PIN 13u

/* Ring buffer sizes are powers of two so that free-running indices can wrap. */
#define RX_BUFFER_SIZE 256u
#define TX_BUFFER_SIZE 256u

static volatile uint8_t rx_buffer[RX_BUFFER_SIZE];
static volatile uint32_t rx_head, rx_tail;
static volatile uint8_t tx_buffer[TX_BUFFER_SIZE];
static volatile uint32_t tx_head, tx_tail;

static void set_field(REG *reg, uint32_t shift, uint32_t width, uint32_t value)
{
    const uint32_t mask = ((1u << width) - 1u) << shift;
    *reg = (*reg & ~mask) | (value << shift);
}

static void pin_output(gpio_regs_t *port, uint32_t pin)
{
    set_field(&port->MODER, pin * 2u, 2u, GPIO_MODE_OUTPUT);
}

static void pin_analog(gpio_regs_t *port, uint32_t pin)
{
    set_field(&port->PUPDR, pin * 2u, 2u, 0u);
    set_field(&port->MODER, pin * 2u, 2u, GPIO_MODE_ANALOG);
}

static void pin_alternate(gpio_regs_t *port, uint32_t pin, uint32_t function)
{
    REG *afr = pin < 8u ? &port->AFRL : &port->AFRH;
    set_field(afr, (pin % 8u) * 4u, 4u, function);
    set_field(&port->OSPEEDR, pin * 2u, 2u, GPIO_SPEED_HIGH);
    set_field(&port->MODER, pin * 2u, 2u, GPIO_MODE_ALTERNATE);
}

static void write_pin(gpio_regs_t *port, uint32_t pin, bool high)
{
    port->BSRR = high ? 1u << pin : 1u << (pin + 16u);
}

/* Waits for at least the given number of core cycles. One round takes 3 cycles or more (SUBS 1, taken branch 2 to 4). */
static void delay_cycles(uint32_t cycles)
{
    uint32_t rounds = cycles / 3u + 1u;
    __asm volatile("1: subs %0, #1\n   bne 1b" : "+r"(rounds) : : "cc");
}

/* 168 MHz from the 8 MHz clock the ST-LINK feeds into HSE, or from the internal 16 MHz oscillator if it is missing. */
static void init_clocks(void)
{
    enum {
        CR_HSION = 1u << 0,
        CR_HSEON = 1u << 16,
        CR_HSERDY = 1u << 17,
        CR_HSEBYP = 1u << 18,
        CR_PLLON = 1u << 24,
        CR_PLLRDY = 1u << 25,
        PLL_SOURCE_HSE = 1u << 22,
        HSE_START_ATTEMPTS = 100000,
    };

    RCC->APB1ENR |= 1u << 28; /* PWR */
    PWR->CR |= 3u << 14;      /* voltage scale 1, required above 144 MHz */

    RCC->CR |= CR_HSEBYP | CR_HSEON;
    uint32_t attempts = HSE_START_ATTEMPTS;
    while ((RCC->CR & CR_HSERDY) == 0u && --attempts > 0u) {
    }

    /* Divide the source to the 2 MHz recommended for low jitter, x168 = 336 MHz, /2 = 168 MHz. */
    const uint32_t from_hse = 4u | PLL_SOURCE_HSE;
    const uint32_t from_hsi = 8u;
    RCC->PLLCFGR = (attempts > 0u ? from_hse : from_hsi) | (168u << 6) | (0u << 16) | (7u << 24);
    RCC->CR |= CR_PLLON;
    while ((RCC->CR & CR_PLLRDY) == 0u) {
    }

    /* Five wait states at 3.3 V, with prefetch and both caches. */
    FLASH->ACR = 5u | (1u << 8) | (1u << 9) | (1u << 10);
    while ((FLASH->ACR & 0xFu) != 5u) {
    }

    /* AHB 168 MHz, APB1 42 MHz (/4), APB2 84 MHz (/2), then switch to the PLL. */
    RCC->CFGR = (5u << 10) | (4u << 13);
    RCC->CFGR |= 2u;
    while (((RCC->CFGR >> 2) & 3u) != 2u) {
    }
}

static void init_cycle_counter(void)
{
    CORE_DEMCR |= 1u << 24;
    DWT->CYCCNT = 0u;
    DWT->CTRL |= 1u;
}

static void init_pins(void)
{
    RCC->AHB1ENR |= 0x3Fu; /* GPIOA..GPIOF */
    data_barrier();

    write_pin(GPIOF, BRIDGE_ENABLE_PIN, false);
    pin_output(GPIOF, BRIDGE_ENABLE_PIN);
    write_pin(GPIOD, ENCODER_CS_PIN, true);
    pin_output(GPIOD, ENCODER_CS_PIN);

    pin_output(GPIOB, BOARD_LED_GREEN);
    pin_output(GPIOB, BOARD_LED_BLUE);
    pin_output(GPIOB, BOARD_LED_RED);

    pin_alternate(GPIOE, 9u, 1u);
    pin_alternate(GPIOE, 11u, 1u);
    pin_alternate(GPIOA, 5u, 5u);
    pin_alternate(GPIOA, 6u, 5u);
    pin_alternate(GPIOA, 7u, 5u);
    pin_alternate(GPIOD, 8u, 7u);
    pin_alternate(GPIOD, 9u, 7u);
    set_field(&GPIOD->PUPDR, 9u * 2u, 2u, GPIO_PULL_UP);

    pin_analog(GPIOA, 3u);
    pin_analog(GPIOC, 0u);
    pin_analog(GPIOC, 3u);
}

static void init_pwm(void)
{
    RCC->APB2ENR |= 1u << 0;
    data_barrier();

    TIM1->PSC = 0u;
    TIM1->ARR = PWM_PERIOD - 1u;
    TIM1->CCR1 = 0u;
    TIM1->CCR2 = 0u;
    /* PWM mode 1 with preload on both channels: a new duty takes effect at the next 50 us period. */
    TIM1->CCMR1 = (6u << 4) | (1u << 3) | (6u << 12) | (1u << 11);
    TIM1->CCER = (1u << 0) | (1u << 4);
    TIM1->EGR = TIM_EGR_UG;
    TIM1->BDTR = TIM_BDTR_MOE;
    TIM1->CR1 = TIM_CR1_ARPE | TIM_CR1_CEN;
}

static void init_encoder_spi(void)
{
    RCC->APB2ENR |= 1u << 12;
    data_barrier();

    /* Master, mode 1 (CPOL 0, CPHA 1), 84 MHz / 16 = 5.25 MHz, software slave select, MSB first. */
    SPI1->CR1 = (1u << 0) | (1u << 2) | (3u << 3) | (1u << 8) | (1u << 9);
    SPI1->CR1 |= 1u << 6;
}

static void init_adc(void)
{
    RCC->APB2ENR |= 1u << 8;
    data_barrier();

    ADC_COMMON_CCR = 1u << 16; /* 84 MHz / 4 = 21 MHz */
    ADC1->CR1 = (1u << 8) | (1u << 7); /* scan, interrupt at the end of the injected sequence */
    ADC1->SMPR2 = 2u << 9;     /* channel 3: 28 cycles */
    ADC1->SMPR1 = (2u << 0) | (2u << 9);
    /* Three injected conversions. With JL = 2 the sequencer starts at JSQ2. */
    ADC1->JSQR = (2u << 20) | (3u << 5) | (10u << 10) | (13u << 15);
    ADC1->CR2 = 1u << 0;
    delay_cycles(3u * (BOARD_CORE_CLOCK_HZ / 1000000u)); /* stabilisation time */

    /* Same priority as the control timer, so that control_update() never interrupts control_sample(). */
    NVIC_IPR[ADC_IRQ] = 1u << 4;
    NVIC_ISER[ADC_IRQ / 32u] = 1u << (ADC_IRQ % 32u);
}

static void init_uart(void)
{
    RCC->APB1ENR |= 1u << 18;
    data_barrier();

    USART3->BRR = (BOARD_APB1_CLOCK_HZ + BOARD_UART_BAUD / 2u) / BOARD_UART_BAUD;
    USART3->CR1 = USART_CR1_UE | USART_CR1_TE | USART_CR1_RE | USART_CR1_RXNEIE;
    NVIC_IPR[USART3_IRQ] = 5u << 4;
    NVIC_ISER[USART3_IRQ / 32u] = 1u << (USART3_IRQ % 32u);
}

void board_init(void)
{
    init_clocks();
    init_cycle_counter();
    init_pins();
    init_pwm();
    init_encoder_spi();
    init_adc();
    init_uart();
}

void board_start_control_timer(void)
{
    RCC->APB1ENR |= 1u << 4;
    data_barrier();

    /* The APB1 timer clock is 84 MHz: divide to 1 MHz, then count one control period. */
    TIM6->PSC = 2u * BOARD_APB1_CLOCK_HZ / 1000000u - 1u;
    TIM6->ARR = 1000000u / BOARD_CONTROL_RATE_HZ - 1u;
    TIM6->EGR = TIM_EGR_UG;
    TIM6->SR = 0u;
    TIM6->DIER = TIM_DIER_UIE;
    NVIC_IPR[TIM6_DAC_IRQ] = 1u << 4;
    NVIC_ISER[TIM6_DAC_IRQ / 32u] = 1u << (TIM6_DAC_IRQ % 32u);
    TIM6->CR1 = TIM_CR1_CEN;
}

void TIM6_DAC_IRQHandler(void)
{
    TIM6->SR = ~TIM_SR_UIF;
    ADC1->CR2 |= ADC_CR2_JSWSTART;
    control_sample();
}

static float adc_volts(uint32_t code)
{
    return ((float)code + 0.5f) * (ADC_REFERENCE_VOLTS / ADC_COUNTS);
}

void ADC_IRQHandler(void)
{
    ADC1->SR = ~ADC_SR_JEOC;
    const board_analog_t analog = {
        .current = (adc_volts(ADC1->JDR1) - CURRENT_OFFSET_VOLTS) / CURRENT_VOLTS_PER_AMP,
        .bus_voltage = adc_volts(ADC1->JDR2) / BUS_DIVIDER_RATIO,
        .temperature = (adc_volts(ADC1->JDR3) - TEMPERATURE_OFFSET_VOLTS) / TEMPERATURE_VOLTS_PER_DEGREE,
    };
    control_update(&analog);
}

static uint8_t spi_exchange(uint8_t data)
{
    while ((SPI1->SR & SPI_SR_TXE) == 0u) {
    }
    SPI1->DR = data;
    while ((SPI1->SR & SPI_SR_RXNE) == 0u) {
    }
    return (uint8_t)SPI1->DR;
}

/* One 16-bit encoder frame as two bytes, framed by chip select. */
static uint16_t encoder_exchange(uint16_t command)
{
    enum { CHIP_SELECT_CYCLES = 60 }; /* 350 ns minimum */

    write_pin(GPIOD, ENCODER_CS_PIN, false);
    delay_cycles(CHIP_SELECT_CYCLES);
    const uint16_t high = spi_exchange((uint8_t)(command >> 8));
    const uint16_t low = spi_exchange((uint8_t)command);
    while ((SPI1->SR & SPI_SR_BSY) != 0u) {
    }
    write_pin(GPIOD, ENCODER_CS_PIN, true);
    delay_cycles(CHIP_SELECT_CYCLES);
    return (uint16_t)((high << 8) | low);
}

bool board_read_encoder(float *angle)
{
    /* The answer to a command arrives in the following frame. */
    (void)encoder_exchange(as5047_read_command(AS5047_REG_ANGLECOM));
    return as5047_decode_angle(encoder_exchange(as5047_read_command(AS5047_REG_NOP)), angle);
}

void board_drive_bridge(bool enable, float duty)
{
    const float magnitude = duty < 0.0f ? -duty : duty;
    const uint32_t compare = (uint32_t)(magnitude * (float)PWM_PERIOD + 0.5f);
    TIM1->CCR1 = duty > 0.0f ? compare : 0u;
    TIM1->CCR2 = duty < 0.0f ? compare : 0u;
    write_pin(GPIOF, BRIDGE_ENABLE_PIN, enable);
}

void board_release_bridge(void)
{
    write_pin(GPIOF, BRIDGE_ENABLE_PIN, false);
    TIM1->BDTR = 0u;
}

void board_set_led(board_led_t led, bool on)
{
    write_pin(GPIOB, (uint32_t)led, on);
}

bool board_uart_read(uint8_t *byte)
{
    if (rx_tail == rx_head) {
        return false;
    }
    *byte = rx_buffer[rx_tail % RX_BUFFER_SIZE];
    rx_tail++;
    return true;
}

bool board_uart_write(const uint8_t *data, size_t length)
{
    if (TX_BUFFER_SIZE - (tx_head - tx_tail) < length) {
        return false;
    }
    for (size_t i = 0; i < length; i++) {
        tx_buffer[(tx_head + i) % TX_BUFFER_SIZE] = data[i];
    }
    tx_head += length;
    disable_interrupts();
    USART3->CR1 |= USART_CR1_TXEIE;
    enable_interrupts();
    return true;
}

void USART3_IRQHandler(void)
{
    const uint32_t status = USART3->SR;
    if ((status & USART_SR_RXNE) != 0u) {
        const uint8_t byte = (uint8_t)USART3->DR;
        if (rx_head - rx_tail < RX_BUFFER_SIZE) {
            rx_buffer[rx_head % RX_BUFFER_SIZE] = byte;
            rx_head++;
        }
    }
    if ((status & USART_SR_TXE) != 0u && (USART3->CR1 & USART_CR1_TXEIE) != 0u) {
        if (tx_tail != tx_head) {
            USART3->DR = tx_buffer[tx_tail % TX_BUFFER_SIZE];
            tx_tail++;
        } else {
            USART3->CR1 &= ~USART_CR1_TXEIE;
        }
    }
}

uint32_t board_cycles(void)
{
    return DWT->CYCCNT;
}
