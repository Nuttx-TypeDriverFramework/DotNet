namespace NuttX.Typed;

/// <summary>
/// Typed peripheral family identifiers mirroring C <c>os_family_kind</c> in <c>nuttx/typed/types.h</c>.
/// </summary>
public enum OsFamilyKind : uint
{
    None = 0,
    Uart = 1,
    Spi = 2,
    I2c = 3,
    Mtd = 4,
    Block = 5,
    UsbDev = 6,
    UsbSerial = 7,
    UsbBulk = 8,
    UsbMsc = 9,
    UsbNet = 10,
    Gpio = 11,
    Pwm = 12,
    Adc = 13,
    AdcStream = 14,
    Can = 15,
    Eth = 16,
    Display = 17,
    Gfx2d = 18,
    Jpeg = 19,
    Input = 20,
    Rtc = 21,
    Wdt = 22,
    Crc = 23,
    Rng = 24,
    Dac = 25,
    Timer = 26
}
