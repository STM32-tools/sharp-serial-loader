using System;
using System.IO.Ports;
using System.IO;
using System.Collections.Generic;

namespace STM32SerialLoader
{
    public class Flasher
    {
        private SerialPort serialPort;
        private const byte ACK = 0x79;
        private const byte NACK = 0x1F;

        public Flasher(string device, int baud = 115200)
        {
            serialPort = new SerialPort(device, baud, Parity.Even, 8, StopBits.One)
            {
                ReadTimeout = 1000,
                WriteTimeout = 1000
            };
            try
            {
                serialPort.Open();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Cannot open serial port! {ex.Message}");
                Environment.Exit(1);
            }
        }

        public void FlushSerial()
        {
            serialPort.DiscardInBuffer();
            serialPort.DiscardOutBuffer();
        }

        public byte GetCRC(IEnumerable<byte> data)
        {
            byte crc = 0x00;
            foreach (var d in data)
                crc ^= d;
            return crc;
        }

        public string IncrementAddress(string addr, int inc)
        {
            int addrHex = Convert.ToInt32(addr, 16);
            addrHex += inc;
            string hexStr = addrHex.ToString("X");
            if (hexStr.Length % 2 == 1)
                hexStr = "0" + hexStr;
            return hexStr;
        }

        public bool CheckReady()
        {
            serialPort.Write(new byte[] { 0x7F }, 0, 1);
            int response = serialPort.ReadByte();
            return response == ACK;
        }

        public void GetCmd()
        {
            serialPort.Write(new byte[] { 0x00, 0xFF }, 0, 2);
            int response = serialPort.ReadByte();
            if (response == ACK)
            {
                int respLen = serialPort.ReadByte();
                byte[] resp = new byte[respLen];
                serialPort.Read(resp, 0, respLen);
                for (int r = 0; r < resp.Length; r++)
                {
                    if (r == 0)
                    {
                        string versionString = resp[r].ToString("X");
                        if (versionString.Length > 1)
                            versionString = versionString.Substring(0, 1) + "." + versionString.Substring(1);
                        Console.WriteLine($"Bootloader Version: {versionString}");
                        Console.WriteLine("Supported Commands:");
                    }
                    else
                    {
                        byte cmd = resp[r];
                        Console.Write($"{cmd:X} ");
                        // Print command names as in Python
                    }
                }
                Console.WriteLine();
            }
            else
            {
                Console.WriteLine("Communication Error!");
                Environment.Exit(1);
            }
        }

        // --- Inserted methods from previous patch ---
        public void GetVersionAndReadProtectionCmd()
        {
            Console.WriteLine("Get Version and Read Protection Status");
            serialPort.Write(new byte[] { 0x01, 0xFE }, 0, 2);
            int response = serialPort.ReadByte();
            if (response == ACK)
            {
                byte[] resp = new byte[3];
                serialPort.Read(resp, 0, 3);
                for (int r = 0; r < resp.Length; r++)
                {
                    if (r == 0)
                    {
                        string versionString = resp[r].ToString("X");
                        if (versionString.Length > 1)
                            versionString = versionString.Substring(0, 1) + "." + versionString.Substring(1);
                        Console.WriteLine($"Bootloader Version: {versionString}");
                        Console.WriteLine("Option Bytes:");
                    }
                    else
                    {
                        Console.Write($"{resp[r]:X} ");
                    }
                }
                Console.WriteLine();
            }
            else
            {
                Console.WriteLine("Communication Error!");
                Environment.Exit(1);
            }
        }

        public void GetIDCmd()
        {
            serialPort.Write(new byte[] { 0x02, 0xFD }, 0, 2);
            int response = serialPort.ReadByte();
            if (response == ACK)
            {
                int respLen = serialPort.ReadByte();
                byte[] resp = new byte[respLen + 1];
                serialPort.Read(resp, 0, respLen + 1);
                int productId = 0;
                foreach (var b in resp)
                    productId = (productId << 8) | b;
                Console.WriteLine($"Product Id: {productId:X}");
            }
            else
            {
                Console.WriteLine("Communication Error!");
                Environment.Exit(1);
            }
        }

        public void ReadMemoryCmd(string addr, int noOfBytes)
        {
            serialPort.Write(new byte[] { 0x11, 0xEE }, 0, 2);
            int response = serialPort.ReadByte();
            if (response == ACK)
            {
                var addrList = new List<byte>(HexStringToBytes(addr));
                addrList.Add(GetCRC(addrList));
                serialPort.Write(addrList.ToArray(), 0, addrList.Count);
                response = serialPort.ReadByte();
                if (response == ACK)
                {
                    byte n = (byte)noOfBytes;
                    serialPort.Write(new byte[] { n, (byte)(~n & 0xFF) }, 0, 2);
                    response = serialPort.ReadByte();
                    if (response == ACK)
                    {
                        Console.WriteLine("Reading bytes from device:");
                        byte[] data = new byte[noOfBytes];
                        serialPort.Read(data, 0, noOfBytes);
                        for (int i = 0; i < data.Length; i++)
                        {
                            if (i % 8 == 0 && i != 0)
                                Console.WriteLine();
                            Console.Write($"{data[i]:X2} ");
                        }
                        Console.WriteLine();
                    }
                }
                else if (response == NACK)
                {
                    Console.WriteLine("Got NACK!");
                }
            }
        }

        public void GoCmd(string addr)
        {
            serialPort.Write(new byte[] { 0x21, 0xDE }, 0, 2);
            int response = serialPort.ReadByte();
            if (response == ACK)
            {
                var addrList = new List<byte>(HexStringToBytes(addr));
                addrList.Add(GetCRC(addrList));
                serialPort.Write(addrList.ToArray(), 0, addrList.Count);
                response = serialPort.ReadByte();
                if (response == ACK)
                    Console.WriteLine("Starting execution...");
                else if (response == NACK)
                    Console.WriteLine("Got NACK!");
            }
        }

        public void EraseMemoryCmd(int noOfPages, int pageNo)
        {
            serialPort.Write(new byte[] { 0x43, 0xBC }, 0, 2);
            int response = serialPort.ReadByte();
            if (response == ACK)
            {
                if (noOfPages == 0xFF)
                {
                    serialPort.Write(new byte[] { 0xFF, 0x00 }, 0, 2);
                    response = serialPort.ReadByte();
                    if (response == ACK)
                        Console.WriteLine("Global Erase Complete");
                    else
                        Console.WriteLine("Could not complete global erase");
                }
            }
            else if (response == NACK)
            {
                Console.WriteLine("Got NACK");
            }
        }

        public void ExtendEraseMemoryCmd(string noOfPages)
        {
            serialPort.Write(new byte[] { 0x44, 0xBB }, 0, 2);
            int response = serialPort.ReadByte();
            if (response == ACK)
            {
                List<byte> packet = new List<byte>();
                if (noOfPages == "0xFFFF")
                {
                    packet.Add(0xFF);
                    packet.Add(0xFF);
                }
                else if (noOfPages == "0xFFFE")
                {
                    packet.Add(0xFF);
                    packet.Add(0xFE);
                }
                else if (noOfPages == "0xFFFD")
                {
                    packet.Add(0xFF);
                    packet.Add(0xFD);
                }
                else
                {
                    // Add support for other cases if needed
                }
                packet.Add(GetCRC(packet));
                serialPort.Write(packet.ToArray(), 0, packet.Count);
                response = serialPort.ReadByte();
                if (response == ACK)
                    Console.WriteLine("Extended erase complete.");
                else
                    Console.WriteLine("Could not complete extended erase.");
            }
            else
            {
                Console.WriteLine("Got NACK");
            }
        }

        public void WriteProtectCmd()
        {
            serialPort.Write(new byte[] { 0x63, 0x9C }, 0, 2);
            int response = serialPort.ReadByte();
            if (response == ACK)
                Console.WriteLine("Write Protect Done.");
        }

        public void WriteUnprotectCmd()
        {
            serialPort.Write(new byte[] { 0x73, 0x8C }, 0, 2);
            int response = serialPort.ReadByte();
            if (response == ACK)
                Console.WriteLine("Write Unprotect Done.");
        }

        public void ReadoutProtectCmd()
        {
            serialPort.Write(new byte[] { 0x82, 0x7D }, 0, 2);
            int response = serialPort.ReadByte();
            if (response == ACK)
                Console.WriteLine("Readout Protect Done.");
        }

        public void ReadoutUnprotectCmd()
        {
            serialPort.Write(new byte[] { 0x92, 0x6D }, 0, 2);
            int response = serialPort.ReadByte();
            if (response == ACK)
                Console.WriteLine("Readout Unprotect Done.");
        }
    }

    class Program
    {
        static void PrintUsage()
        {
            Console.WriteLine("Usage: SerialLoader -d <device> [-b baud] [-c] [-v] [-i] [-r addr bytes] [-g addr] [-e pages pageNo] [-x code] [-f file addr] [-wp] [-wu] [-rp] [-ru]");
        }

        static void Main(string[] args)
        {
            string device = null;
            int baud = 115200;
            bool getCmds = false;
            bool getVersion = false;
            bool getId = false;
            (string addr, int count)? readMem = null;
            string goAddr = null;
            (int pages, int pageNo)? erase = null;
            string extendErase = null;
            (string file, string addr)? flashBin = null;
            bool doWriteProtect = false, doWriteUnprotect = false, doReadoutProtect = false, doReadoutUnprotect = false;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-d":
                        if (i + 1 < args.Length) device = args[++i]; else { Console.WriteLine("-d requires a device"); return; }
                        break;
                    case "-b":
                        if (i + 1 < args.Length && int.TryParse(args[i + 1], out int bVal)) { baud = bVal; i++; }
                        else { Console.WriteLine("Invalid baud value"); return; }
                        break;
                    case "-c": getCmds = true; break;
                    case "-v": getVersion = true; break;
                    case "-i": getId = true; break;
                    case "-r":
                        if (i + 2 < args.Length && int.TryParse(args[i + 2], out int readCount))
                        { readMem = (args[i + 1], readCount); i += 2; }
                        else { Console.WriteLine("-r requires <address> <bytes>"); return; }
                        break;
                    case "-g":
                        if (i + 1 < args.Length) { goAddr = args[++i]; }
                        else { Console.WriteLine("-g requires <address>"); return; }
                        break;
                    case "-e":
                        if (i + 2 < args.Length && int.TryParse(args[i + 1], out int pages) && int.TryParse(args[i + 2], out int pageNo))
                        { erase = (pages, pageNo); i += 2; }
                        else { Console.WriteLine("-e requires <pages> <pageNo>"); return; }
                        break;
                    case "-x":
                        if (i + 1 < args.Length) { extendErase = args[++i]; }
                        else { Console.WriteLine("-x requires <code>"); return; }
                        break;
                    case "-f":
                        if (i + 2 < args.Length) { flashBin = (args[i + 1], args[i + 2]); i += 2; }
                        else { Console.WriteLine("-f requires <file> <address>"); return; }
                        break;
                    case "-wp": doWriteProtect = true; break;
                    case "-wu": doWriteUnprotect = true; break;
                    case "-rp": doReadoutProtect = true; break;
                    case "-ru": doReadoutUnprotect = true; break;
                    case "-h": case "--help": PrintUsage(); return;
                    default:
                        Console.WriteLine($"Unknown arg: {args[i]}");
                        PrintUsage();
                        return;
                }
            }

            if (device == null)
            {
                Console.WriteLine("No device selected");
                PrintUsage();
                return;
            }
            if (baud < 1200 || baud > 115200)
            {
                Console.WriteLine("Baud Rate should be between 1200 and 115200");
                return;
            }

            var flasher = new Flasher(device, baud);
            if (!flasher.CheckReady())
            {
                Console.WriteLine("Cannot init device.");
                return;
            }

            if (getId)
            {
                flasher.GetIDCmd();
                flasher.FlushSerial();
            }
            if (getCmds)
            {
                flasher.GetCmd();
                flasher.FlushSerial();
            }
            if (getVersion)
            {
                flasher.GetVersionAndReadProtectionCmd();
                flasher.FlushSerial();
            }
            if (readMem.HasValue)
            {
                string addr = NormalizeAddress(readMem.Value.addr);
                flasher.ReadMemoryCmd(addr, readMem.Value.count);
            }
            if (goAddr != null)
            {
                goAddr = NormalizeAddress(goAddr);
                flasher.GoCmd(goAddr);
            }
            if (erase.HasValue)
            {
                flasher.EraseMemoryCmd(erase.Value.pages, erase.Value.pageNo);
            }
            if (extendErase != null)
            {
                flasher.ExtendEraseMemoryCmd(extendErase);
            }
            if (flashBin.HasValue)
            {
                string a = flashBin.Value.addr;
                if (a.Length % 2 == 1) a = "0" + a;
                flasher.WriteBinary(flashBin.Value.file, a);
            }
            if (doWriteProtect) flasher.WriteProtectCmd();
            if (doWriteUnprotect) flasher.WriteUnprotectCmd();
            if (doReadoutProtect) flasher.ReadoutProtectCmd();
            if (doReadoutUnprotect) flasher.ReadoutUnprotectCmd();
        }

        static string NormalizeAddress(string addr)
        {
            if (addr.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                addr = addr.Substring(2);
            if (addr.Length < 8)
                addr = addr.PadLeft(8, '0');
            return addr;
        }
    }
}
