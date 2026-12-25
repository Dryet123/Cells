#!/usr/bin/env python3
"""Creates virtual HID devices through /dev/uhid and checks that Cells reads their levels.

    sudo modprobe uhid
    sudo python3 tests/virtual-devices.py path/to/cells

The devices are real to the kernel: they get sysfs entries and hidraw nodes, and Cells talks to them with the
same system calls it uses for a receiver. Needs root for /dev/uhid and the nodes it creates.
"""
import json
import os
import struct
import subprocess
import sys
import tempfile
import threading
import time

DESTROY, OUTPUT, GET_REPORT, GET_REPORT_REPLY, CREATE2, INPUT2, SET_REPORT, SET_REPORT_REPLY = 1, 6, 9, 10, 11, 12, 13, 14
USB, BLUETOOTH = 3, 5

BUTTONS_AND_AXES = """05 09 19 01 29 05 15 00 25 01 95 05 75 01 81 02 95 01 75 03 81 03
    05 01 09 30 09 31 15 81 25 7f 75 08 95 02 81 06"""
COMPX = f"""05 01 09 02 a1 01 85 01 09 01 a1 00 {BUTTONS_AND_AXES} c0 c0
    06 02 ff 09 02 a1 01 85 08 15 00 26 ff 00 75 08 95 10 09 02 81 00 09 02 91 00 c0"""
RAZER = f"""05 01 09 02 a1 01 09 01 a1 00 {BUTTONS_AND_AXES} c0
    06 00 ff 09 02 15 00 26 ff 00 75 08 95 5a b1 02 c0"""
KEYBOARD = """05 01 09 06 a1 01 85 01 05 07 19 e0 29 e7 15 00 25 01 75 01 95 08 81 02
    95 06 75 08 15 00 26 ff 00 05 07 19 00 29 ff 81 00
    85 02 05 06 09 20 15 00 26 64 00 75 08 95 01 81 02 c0"""


class Device:
    def __init__(self, name, bus, vendor, product, descriptor, unique=""):
        self.fd = os.open("/dev/uhid", os.O_RDWR | os.O_CLOEXEC)
        rd = bytes.fromhex(descriptor)
        os.write(self.fd, struct.pack("<I128s64s64sHHIIII4096s", CREATE2, name.encode(), b"", unique.encode(),
                                      len(rd), bus, vendor, product, 0, 0, rd))
        threading.Thread(target=self.serve, daemon=True).start()

    def serve(self):
        while True:
            event = os.read(self.fd, 8192)
            kind = struct.unpack_from("<I", event)[0]
            if kind == OUTPUT:
                size = struct.unpack_from("<H", event, 4 + 4096)[0]
                reply = self.output(event[4:4 + size])
                if reply:
                    os.write(self.fd, struct.pack("<IH", INPUT2, len(reply)) + reply)
            elif kind == SET_REPORT:
                request, _, _, size = struct.unpack_from("<IBBH", event, 4)
                self.set_feature(event[12:12 + size])
                os.write(self.fd, struct.pack("<IIH", SET_REPORT_REPLY, request, 0))
            elif kind == GET_REPORT:
                request, number, _ = struct.unpack_from("<IBB", event, 4)
                data = self.get_report(number)
                os.write(self.fd, struct.pack("<IIHH", GET_REPORT_REPLY, request, 0 if data else 5, len(data)) + data)

    def output(self, data):
        return b""

    def set_feature(self, data):
        pass

    def get_report(self, number):
        return b""


class CompxMouse(Device):
    """A cheap 2.4 GHz receiver: a mouse collection and the 17-byte vendor report 08 on one interface."""

    def __init__(self):
        super().__init__("Test Compx Mouse", USB, 0x25A7, 0xFA7B, COMPX)

    def output(self, data):
        reply = bytearray(17)
        reply[0], reply[1] = 0x08, data[1]
        reply[6] = {0x03: 1, 0x04: 73}.get(data[1], 0)
        reply[16] = (0x55 - sum(reply[:16])) & 0xFF
        return bytes(reply)


class RazerMouse(Device):
    """A 90-byte feature report without a report id, level 0..255, charging."""

    def __init__(self):
        self.command = 0
        self.transaction = 0
        super().__init__("Razer Test Viper", USB, 0x1532, 0x00A6, RAZER)

    def set_feature(self, data):
        self.transaction, self.command = data[2], data[8]

    def get_report(self, number):
        reply = bytearray(91)
        reply[1], reply[2], reply[7], reply[8] = 0x02, self.transaction, 0x07, self.command
        reply[10] = {0x80: 128, 0x84: 1}.get(self.command, 0)
        return bytes(reply)


class BluetoothKeyboard(Device):
    """No vendor protocol, only the standard battery strength, which the kernel turns into a power supply."""

    def __init__(self):
        super().__init__("Test Bluetooth Keyboard", BLUETOOTH, 0x1234, 0x5678, KEYBOARD, "02:00:00:00:be:ef")

    def get_report(self, number):
        return bytes([2, 41]) if number == 2 else b""


def main():
    cells = os.path.abspath(sys.argv[1])
    devices = [CompxMouse(), RazerMouse(), BluetoothKeyboard()]
    time.sleep(1)
    # The kernel asks for the battery level when it first hears from the device.
    os.write(devices[2].fd, struct.pack("<IH", INPUT2, 2) + bytes([2, 41]))

    with tempfile.TemporaryDirectory() as data:
        env = dict(os.environ, CELLS_DATA_DIR=data)
        report = subprocess.run([cells, "scan"], env=env, text=True, stdout=subprocess.PIPE, timeout=60).stdout
        print(report)
        daemon = subprocess.Popen([cells, "daemon"], env=env)
        time.sleep(8)
        with open(os.path.join(data, "run", "state.json")) as f:
            state = json.load(f)
        daemon.terminate()
        daemon.wait(10)
        errors = os.path.join(data, "errors.log")
        if os.path.exists(errors):
            print(open(errors).read())

    found = {d["name"]: (d["kind"], d["level"], d["charging"], d["key"]) for d in state["devices"]}
    expected = {
        "Test Compx Mouse": ("Mouse", 73, False, "compx:25a7:fa7b"),
        "Razer Test Viper": ("Mouse", 50, True, "razer:razer test viper"),
        "Test Bluetooth Keyboard": ("Keyboard", 41, False, "bt:02:00:00:00:be:ef"),
    }
    lines = []
    failed = False
    for name, want in expected.items():
        ok = found.get(name) == want
        failed |= not ok
        lines.append(f"{'ok' if ok else 'FAIL'} {name}: {found.get(name)}" + ("" if ok else f", expected {want}"))
    print("\n".join(lines))
    if os.environ.get("GITHUB_ACTIONS"):
        # Shown on the run page itself, with the whole report when something is wrong.
        text = "\n".join(lines + ([report] if failed else []))
        print("::error::" if failed else "::notice::", text.replace("%", "%25").replace("\n", "%0A"), sep="")
    return 1 if failed else 0


sys.exit(main())
