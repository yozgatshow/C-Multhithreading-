"""Compares the register offsets in src/stm32f429.h with ST's SVD description of the STM32F429.

Usage: python3 tests/check_registers.py path/to/STM32F429x.svd
The SVD file is not part of this repository; it ships with STM32CubeIDE and with the cmsis-svd package.
"""
import re
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ElementTree
from pathlib import Path

HEADER = Path(__file__).resolve().parent.parent / "src" / "stm32f429.h"

# TIM6 is a basic timer: it shares the register layout of TIM1 but lacks these.
NOT_PRESENT = {"TIM6": {"SMCR", "CCMR1", "CCMR2", "CCER", "RCR", "CCR1", "CCR2", "CCR3", "CCR4", "BDTR"}}

# Names that ST's file spells differently.
RENAMES = {"CCMR1": "CCMR1_Output", "CCMR2": "CCMR2_Output"}


def header_offsets():
    """Returns {peripheral: (base, {register: offset})} computed by the compiler itself."""
    text = HEADER.read_text()
    structs = {name: re.findall(r"\b([A-Z][A-Z0-9]*)\b(?=\s*[,;\[])", body.replace("REG", ""))
               for body, name in re.findall(r"typedef struct \{(.*?)\} (\w+);", text, re.S)}
    instances = re.findall(r"#define (\w+) \(\((\w+) \*\)(0x[0-9A-Fa-f]+)u\)", text)
    lines = ['#include <stdio.h>', f'#include "{HEADER}"', "int main(void) {"]
    for peripheral, struct, base in instances:
        for register in structs.get(struct, ()):
            lines.append(f'printf("{peripheral} {base} {register} %zu\\n", offsetof({struct}, {register}));')
    lines.append("return 0; }")
    with tempfile.TemporaryDirectory() as folder:
        source, program = Path(folder, "offsets.c"), Path(folder, "offsets")
        source.write_text("\n".join(lines).replace("__asm", "//"))
        # The inline Cortex-M instructions are never called, but a PC assembler would still reject them.
        header_copy = Path(folder, "stm32f429.h")
        header_copy.write_text(re.sub(r"static inline void.*?\n}\n", "", text, flags=re.S))
        source.write_text(source.read_text().replace(str(HEADER), str(header_copy)))
        subprocess.run(["cc", str(source), "-o", str(program)], check=True)
        output = subprocess.run([str(program)], check=True, capture_output=True, text=True).stdout
    result = {}
    for line in output.splitlines():
        peripheral, base, register, offset = line.split()
        result.setdefault(peripheral, (int(base, 16), {}))[1][register] = int(offset)
    return result


def svd_offsets(path):
    root = ElementTree.parse(path).getroot()
    peripherals = {p.findtext("name"): p for p in root.iter("peripheral")}
    result = {}
    for name, peripheral in peripherals.items():
        source = peripherals[peripheral.get("derivedFrom")] if peripheral.get("derivedFrom") else peripheral
        registers = {r.findtext("name"): int(r.findtext("addressOffset"), 0) for r in source.iter("register")}
        result[name] = (int(peripheral.findtext("baseAddress"), 0), registers)
    return result


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    svd = svd_offsets(sys.argv[1])
    checked, problems = 0, []
    for name, (base, registers) in header_offsets().items():
        if name not in svd:
            print(f"{name}: not described in the SVD file (core peripheral), skipped")
            continue
        svd_base, svd_registers = svd[name]
        if base != svd_base:
            problems.append(f"{name}: base {base:#x}, SVD says {svd_base:#x}")
        for register, offset in registers.items():
            if register in NOT_PRESENT.get(name, ()):
                continue
            expected = svd_registers.get(register, svd_registers.get(RENAMES.get(register)))
            if expected is None:
                problems.append(f"{name}.{register}: missing in the SVD file")
            elif expected != offset:
                problems.append(f"{name}.{register}: offset {offset:#x}, SVD says {expected:#x}")
            checked += 1
    print(f"{checked} registers checked, {len(problems)} problems")
    for problem in problems:
        print(" ", problem)
    sys.exit(1 if problems else 0)


main()
