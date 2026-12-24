// The raw Win32 serial layer. This file is the original Win32Serial.cs (CreateFile / DCB / overlapped WaitCommEvent + ReadFile)
// carried over unchanged in behaviour. The only additions: Open() can take the full SerialSettings (data bits, parity,
// stop bits, flow control) - with the default settings it does exactly what the old 8N1 Open() did.
#nullable disable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Mizan.Core.Settings;
using Microsoft.Win32;

namespace Mizan.Scale
{
    /// <summary>
    /// Raw Win32-API serial port — the same layer ERTERM / native C++ terminals use.
    /// Zero System.IO.Ports dependency: CreateFile -> GetCommState/SetCommState ->
    /// SetCommTimeouts -> SetCommMask -> EscapeCommFunction -> overlapped WaitCommEvent + ReadFile.
    /// </summary>
    internal sealed class Win32Serial : IDisposable
    {
        // ═══ WIN32 CONSTANTS ════════════════════════════════════════
        const uint GENERIC_READ         = 0x80000000;
        const uint GENERIC_WRITE        = 0x40000000;
        const uint OPEN_EXISTING        = 3;
        const uint FILE_FLAG_OVERLAPPED = 0x40000000;

        const uint PURGE_RXCLEAR = 0x0008;
        const uint PURGE_TXCLEAR = 0x0004;
        const uint PURGE_RXABORT = 0x0002;
        const uint PURGE_TXABORT = 0x0001;

        const uint SETRTS = 3;
        const uint CLRRTS = 4;
        const uint SETDTR = 5;
        const uint CLRDTR = 6;

        const uint EV_RXCHAR = 0x0001;
        const uint EV_ERR    = 0x0080;

        const int ERROR_FILE_NOT_FOUND = 2;
        const int ERROR_ACCESS_DENIED  = 5;
        const int ERROR_GEN_FAILURE    = 31;
        const int ERROR_IO_PENDING     = 997;

        const uint WAIT_OBJECT_0 = 0x00000000;
        const uint INFINITE      = 0xFFFFFFFF;

        const int RX_BUF_SIZE = 1024;

        static readonly IntPtr INVALID_HANDLE = new IntPtr(-1);

        // ═══ WIN32 STRUCTS ══════════════════════════════════════════
        [StructLayout(LayoutKind.Sequential)]
        struct DCB
        {
            public uint DCBlength;
            public uint BaudRate;
            public uint Flags;        // packed bitfield — see BuildFlags
            public ushort wReserved;
            public ushort XonLim;
            public ushort XoffLim;
            public byte ByteSize;
            public byte Parity;
            public byte StopBits;
            public byte XonChar;
            public byte XoffChar;
            public byte ErrorChar;
            public byte EofChar;
            public byte EvtChar;
            public ushort wReserved1;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct COMMTIMEOUTS
        {
            public uint ReadIntervalTimeout;
            public uint ReadTotalTimeoutMultiplier;
            public uint ReadTotalTimeoutConstant;
            public uint WriteTotalTimeoutMultiplier;
            public uint WriteTotalTimeoutConstant;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct OVERLAPPED
        {
            public IntPtr Internal;
            public IntPtr InternalHigh;
            public uint Offset;
            public uint OffsetHigh;
            public IntPtr hEvent;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct COMSTAT
        {
            public uint Flags;
            public uint cbInQue;
            public uint cbOutQue;
        }

        // ═══ P/INVOKE ═══════════════════════════════════════════════
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        static extern IntPtr CreateFile(string fileName, uint access, uint shareMode,
            IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetCommState(IntPtr hFile, ref DCB dcb);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetCommState(IntPtr hFile, ref DCB dcb);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetCommTimeouts(IntPtr hFile, ref COMMTIMEOUTS timeouts);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetCommMask(IntPtr hFile, uint evtMask);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool WaitCommEvent(IntPtr hFile, IntPtr pEvtMask, IntPtr pOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ReadFile(IntPtr hFile, IntPtr buffer, uint nBytesToRead,
            out uint nBytesRead, IntPtr pOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetOverlappedResult(IntPtr hFile, IntPtr pOverlapped,
            out uint bytesTransferred, bool wait);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool PurgeComm(IntPtr hFile, uint flags);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool EscapeCommFunction(IntPtr hFile, uint function);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ClearCommError(IntPtr hFile, out uint errors, ref COMSTAT stat);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr CreateEvent(IntPtr lpEventAttributes, bool manualReset, bool initialState, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ResetEvent(IntPtr hEvent);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetEvent(IntPtr hEvent);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern uint WaitForMultipleObjects(uint count, IntPtr[] handles, bool waitAll, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CancelIo(IntPtr hFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CancelIoEx(IntPtr hFile, IntPtr pOverlapped);

        // ═══ DCB FLAG HELPERS ═══════════════════════════════════════
        // Bit layout of DCB.Flags:
        //   0     fBinary           = 1 (required on Win32)
        //   1     fParity           = 0
        //   2     fOutxCtsFlow      = 0
        //   3     fOutxDsrFlow      = 0
        //   4-5   fDtrControl       = 0 (DISABLE) or 1 (ENABLE)
        //   6     fDsrSensitivity    = 0
        //   7     fTXContinueOnXoff = 0
        //   8     fOutX             = 0
        //   9     fInX              = 0
        //   10    fErrorChar        = 0
        //   11    fNull             = 0
        //   12-13 fRtsControl       = 0 (DISABLE) or 1 (ENABLE)
        //   14    fAbortOnError     = 0 (never stall reader on framing glitches)
        internal static uint BuildFlags(SerialSettings cfg, bool dtr, bool rts)
        {
            uint f = 1u;                                            // fBinary = 1
            if (cfg.Parity != SerialParity.None) f |= (1u << 1);    // fParity (check parity on receive)

            bool ctsFlow = cfg.FlowControl == SerialFlowControl.RtsCts;
            bool dsrFlow = cfg.FlowControl == SerialFlowControl.DsrDtr;
            if (ctsFlow) f |= (1u << 2);                            // fOutxCtsFlow
            if (dsrFlow) f |= (1u << 3);                            // fOutxDsrFlow
            if (cfg.FlowControl == SerialFlowControl.XonXoff)
                f |= (1u << 8) | (1u << 9);                         // fOutX | fInX

            if (dsrFlow)      f |= (2u << 4);                       // DTR_CONTROL_HANDSHAKE
            else if (dtr)     f |= (1u << 4);                       // DTR_CONTROL_ENABLE

            if (ctsFlow)      f |= (2u << 12);                      // RTS_CONTROL_HANDSHAKE
            else if (rts)     f |= (1u << 12);                      // RTS_CONTROL_ENABLE
            return f;
        }

        static string FormatWin32Error(int err)
        {
            try { return new Win32Exception(err).Message + " (Win32 error " + err + ")"; }
            catch { return "Win32 error " + err; }
        }

        // ═══ PUBLIC SURFACE ═════════════════════════════════════════
        /// <summary>Fired on the reader thread when bytes arrive from the port.</summary>
        public event Action<string> DataReceived;

        /// <summary>True while the port handle is open and the reader loop is healthy.</summary>
        public bool IsOpen { get { return hPort != INVALID_HANDLE && hPort != IntPtr.Zero && !disposed && !broken; } }

        /// <summary>The COM port name that was opened (e.g. "COM5").</summary>
        public string PortName { get; private set; }

        IntPtr hPort = INVALID_HANDLE;
        IntPtr hStopEvent = IntPtr.Zero;
        Thread readerThread;
        volatile bool disposed;
        volatile bool broken;

        public enum OpenResult { OK, Busy, NotFound, GenFailure, Error }

        /// <summary>
        /// Opens a COM port using the raw Win32 serial API (CreateFile -> DCB 8N1 -> DTR/RTS ->
        /// timeouts -> overlapped WaitCommEvent/ReadFile loop), matching native terminal tools like ERTERM.
        /// </summary>
        public OpenResult Open(string portName, int baud, bool dtr, bool rts, out string detail)
        {
            return Open(portName, new SerialSettings { BaudRate = baud }, dtr, rts, out detail);   // 8N1, no flow control
        }

        /// <summary>Same as above with every line setting taken from <paramref name="cfg"/> (baud, data bits, parity, stop bits, flow control).</summary>
        public OpenResult Open(string portName, SerialSettings cfg, bool dtr, bool rts, out string detail)
        {
            int baud = cfg.BaudRate;
            detail = "";
            if (hPort != INVALID_HANDLE && hPort != IntPtr.Zero) Close();

            string path = portName.StartsWith(@"\\") ? portName : @"\\.\" + portName;
            IntPtr h = CreateFile(path,
                GENERIC_READ | GENERIC_WRITE,
                0,                        // exclusive access
                IntPtr.Zero,
                OPEN_EXISTING,
                FILE_FLAG_OVERLAPPED,     // overlapped I/O so WaitCommEvent / Close never deadlock
                IntPtr.Zero);

            if (h == INVALID_HANDLE)
            {
                int err = Marshal.GetLastWin32Error();
                detail = FormatWin32Error(err);
                if (err == ERROR_ACCESS_DENIED)  return OpenResult.Busy;
                if (err == ERROR_FILE_NOT_FOUND) return OpenResult.NotFound;
                return OpenResult.Error;
            }

            var dcb = new DCB { DCBlength = (uint)Marshal.SizeOf(typeof(DCB)) };
            if (!GetCommState(h, ref dcb))
            {
                int err = Marshal.GetLastWin32Error();
                detail = "GetCommState: " + FormatWin32Error(err);
                CloseHandle(h);
                return OpenResult.Error;
            }

            uint origBaud     = dcb.BaudRate;
            byte origByteSize = dcb.ByteSize;
            byte origParity   = dcb.Parity;
            byte origStopBits = dcb.StopBits;

            dcb.BaudRate = (uint)baud;
            dcb.ByteSize = (byte)cfg.DataBits;
            dcb.Parity   = (byte)cfg.Parity;      // 0 = NOPARITY
            dcb.StopBits = (byte)cfg.StopBits;    // 0 = ONESTOPBIT
            dcb.Flags    = BuildFlags(cfg, dtr, rts);
            if (cfg.FlowControl == SerialFlowControl.XonXoff)
            {
                dcb.XonChar = 0x11;   // XON  (DC1)
                dcb.XoffChar = 0x13;  // XOFF (DC3)
                dcb.XonLim = 1024;
                dcb.XoffLim = 1024;
            }

            bool nudgedBaud;
            string commNote;
            OpenResult stateRes = ApplyCommState(
                h, ref dcb, baud, origBaud, origByteSize, origParity, origStopBits,
                out nudgedBaud, out commNote);
            if (stateRes != OpenResult.OK)
            {
                detail = commNote;
                CloseHandle(h);
                return stateRes;
            }

            var timeouts = new COMMTIMEOUTS
            {
                ReadIntervalTimeout         = 50,
                ReadTotalTimeoutMultiplier   = 0,
                ReadTotalTimeoutConstant     = 100,
                WriteTotalTimeoutMultiplier  = 0,
                WriteTotalTimeoutConstant    = 500
            };
            if (!SetCommTimeouts(h, ref timeouts))
            {
                int err = Marshal.GetLastWin32Error();
                detail = "SetCommTimeouts: " + FormatWin32Error(err);
                CloseHandle(h);
                return OpenResult.Error;
            }

            SetCommMask(h, EV_RXCHAR | EV_ERR);

            // Assert or clear modem control lines explicitly (belt + suspenders with DCB.Flags).
            // With a hardware handshake the driver owns that line, so it is left alone.
            if (dtr && cfg.FlowControl != SerialFlowControl.DsrDtr) EscapeCommFunction(h, SETDTR);
            if (rts && cfg.FlowControl != SerialFlowControl.RtsCts) EscapeCommFunction(h, SETRTS);

            // If we nudged baud rate on a CH340 driver, let any mid-frame UART byte finish before purging
            if (nudgedBaud) Thread.Sleep(20);
            PurgeComm(h, PURGE_RXABORT | PURGE_TXABORT | PURGE_RXCLEAR | PURGE_TXCLEAR);

            IntPtr stopEv = CreateEvent(IntPtr.Zero, true, false, null);
            if (stopEv == IntPtr.Zero)
            {
                detail = "CreateEvent: " + FormatWin32Error(Marshal.GetLastWin32Error());
                CloseHandle(h);
                return OpenResult.Error;
            }

            hPort      = h;
            hStopEvent = stopEv;
            PortName   = portName;
            disposed   = false;
            broken     = false;

            readerThread = new Thread(ReaderLoop)
            {
                IsBackground = true,
                Name = "Win32Serial_" + portName,
                Priority = ThreadPriority.AboveNormal
            };
            readerThread.Start();

            detail = cfg.Describe() + (dtr ? ", DTR" : "") + (rts ? ", RTS" : "") + commNote;
            return OpenResult.OK;
        }

        // Applies DCB settings, handling the WCH CH340 Windows 10/11 driver quirk where
        // SetCommState returns ERROR_GEN_FAILURE (31) when BaudRate equals the driver's cached baud.
        static OpenResult ApplyCommState(
            IntPtr h, ref DCB dcb, int targetBaud,
            uint origBaud, byte origByteSize, byte origParity, byte origStopBits,
            out bool nudgedBaud, out string note)
        {
            nudgedBaud = false;
            note = "";

            if (SetCommState(h, ref dcb))
                return OpenResult.OK;

            int err = Marshal.GetLastWin32Error();
            if (err == ERROR_GEN_FAILURE)
            {
                // Nudge to a different baud rate and back to force the CH340 driver to re-latch divisor/DCB
                uint altBaud = (targetBaud == 4800) ? 9600u : 4800u;
                dcb.BaudRate = altBaud;
                bool nudgeOk = SetCommState(h, ref dcb);
                dcb.BaudRate = (uint)targetBaud;
                if (nudgeOk && SetCommState(h, ref dcb))
                {
                    nudgedBaud = true;
                    note = " [baud-nudge]";
                    return OpenResult.OK;
                }

                err = Marshal.GetLastWin32Error();

                // Last-resort fallback: if the port's existing state already matches the wanted framing @ targetBaud,
                // keep the handle open and continue (some virtual/USB UARTs reject SetCommState yet read fine).
                if (origBaud == (uint)targetBaud && origByteSize == dcb.ByteSize && origParity == dcb.Parity && origStopBits == dcb.StopBits)
                {
                    note = " [existing DCB]";
                    return OpenResult.OK;
                }
            }

            note = "SetCommState: " + FormatWin32Error(err);
            return (err == ERROR_GEN_FAILURE) ? OpenResult.GenFailure : OpenResult.Error;
        }

        /// <summary>
        /// True if the handle is still valid and the USB/serial device responds to ClearCommError.
        /// </summary>
        public bool LooksAlive()
        {
            if (!IsOpen) return false;
            try
            {
                uint errors;
                var stat = new COMSTAT();
                return ClearCommError(hPort, out errors, ref stat);
            }
            catch { return false; }
        }

        /// <summary>Stops the reader thread cleanly and closes the Win32 port handle.</summary>
        public void Close()
        {
            disposed = true;

            IntPtr stopEv = hStopEvent;
            if (stopEv != IntPtr.Zero)
            {
                try { SetEvent(stopEv); } catch { }
            }

            IntPtr h = hPort;
            if (h != INVALID_HANDLE && h != IntPtr.Zero)
            {
                // CancelIoEx cancels overlapped I/O across threads (Vista+); ReaderLoop also runs CancelIo on its own thread.
                try { CancelIoEx(h, IntPtr.Zero); }
                catch { }
            }

            Thread t = readerThread;
            readerThread = null;
            if (t != null && t.IsAlive)
            {
                try { t.Join(1500); } catch { }
            }

            hPort = INVALID_HANDLE;
            if (h != INVALID_HANDLE && h != IntPtr.Zero)
            {
                try { CloseHandle(h); } catch { }
            }

            hStopEvent = IntPtr.Zero;
            if (stopEv != IntPtr.Zero)
            {
                try { CloseHandle(stopEv); } catch { }
            }

            PortName = "";
        }

        public void Dispose()
        {
            Close();
        }

        // ═══ BACKGROUND READER ══════════════════════════════════════
        // Allocates unmanaged OVERLAPPED + RX buffer so GC compaction can never move memory
        // while kernel overlapped I/O holds pointers to them.
        void ReaderLoop()
        {
            IntPtr h = hPort;
            IntPtr stopEv = hStopEvent;
            if (h == INVALID_HANDLE || h == IntPtr.Zero || stopEv == IntPtr.Zero) return;

            IntPtr hWaitEvent = CreateEvent(IntPtr.Zero, true, false, null);
            IntPtr hReadEvent = CreateEvent(IntPtr.Zero, true, false, null);
            if (hWaitEvent == IntPtr.Zero || hReadEvent == IntPtr.Zero)
            {
                if (hWaitEvent != IntPtr.Zero) CloseHandle(hWaitEvent);
                if (hReadEvent != IntPtr.Zero) CloseHandle(hReadEvent);
                broken = true;
                return;
            }

            int ovSize = Marshal.SizeOf(typeof(OVERLAPPED));
            IntPtr pWaitOv  = Marshal.AllocHGlobal(ovSize);
            IntPtr pReadOv  = Marshal.AllocHGlobal(ovSize);
            IntPtr pEvtMask = Marshal.AllocHGlobal(4);
            IntPtr pRxBuf   = Marshal.AllocHGlobal(RX_BUF_SIZE);
            var managedBuf  = new byte[RX_BUF_SIZE];
            var waitHandles = new IntPtr[] { hWaitEvent, stopEv };

            try
            {
                // Drain any bytes that arrived between PurgeComm and entering the wait loop
                if (!DrainPort(h, stopEv, pRxBuf, managedBuf, pReadOv, hReadEvent))
                    return;

                while (!disposed)
                {
                    ResetEvent(hWaitEvent);
                    var waitOv = new OVERLAPPED { hEvent = hWaitEvent };
                    Marshal.StructureToPtr(waitOv, pWaitOv, false);
                    Marshal.WriteInt32(pEvtMask, 0);

                    bool ok = WaitCommEvent(h, pEvtMask, pWaitOv);
                    if (!ok)
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (err != ERROR_IO_PENDING)
                        {
                            if (!disposed) broken = true;
                            break;
                        }

                        // Sleep until an RX/ERR event occurs OR Close() sets hStopEvent.
                        // Using INFINITE ensures we never re-call WaitCommEvent while one is pending.
                        uint waitResult = WaitForMultipleObjects(2, waitHandles, false, INFINITE);
                        if (disposed || waitResult != WAIT_OBJECT_0)
                        {
                            if (!disposed && waitResult != WAIT_OBJECT_0 + 1) broken = true;
                            break;
                        }

                        uint transferred;
                        if (!GetOverlappedResult(h, pWaitOv, out transferred, false))
                        {
                            if (!disposed) broken = true;
                            break;
                        }
                    }

                    if (disposed) break;

                    if (!DrainPort(h, stopEv, pRxBuf, managedBuf, pReadOv, hReadEvent))
                        break;
                }
            }
            catch
            {
                if (!disposed) broken = true;
            }
            finally
            {
                // Cancel overlapped I/O on the SAME thread that issued it before freeing native structs
                try { CancelIo(h); } catch { }
                CloseHandle(hWaitEvent);
                CloseHandle(hReadEvent);
                Marshal.FreeHGlobal(pWaitOv);
                Marshal.FreeHGlobal(pReadOv);
                Marshal.FreeHGlobal(pEvtMask);
                Marshal.FreeHGlobal(pRxBuf);
            }
        }

        bool DrainPort(IntPtr h, IntPtr stopEv, IntPtr pRxBuf, byte[] managedBuf, IntPtr pReadOv, IntPtr hReadEvent)
        {
            var readWaitHandles = new IntPtr[] { hReadEvent, stopEv };

            while (!disposed)
            {
                uint errors;
                var stat = new COMSTAT();
                if (!ClearCommError(h, out errors, ref stat))
                {
                    if (!disposed) broken = true;
                    return false;
                }

                if (stat.cbInQue == 0)
                    return true;

                uint toRead = Math.Min(stat.cbInQue, (uint)RX_BUF_SIZE);
                ResetEvent(hReadEvent);
                var readOv = new OVERLAPPED { hEvent = hReadEvent };
                Marshal.StructureToPtr(readOv, pReadOv, false);

                uint bytesRead;
                bool ok = ReadFile(h, pRxBuf, toRead, out bytesRead, pReadOv);
                if (!ok)
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err == ERROR_IO_PENDING)
                    {
                        uint w = WaitForMultipleObjects(2, readWaitHandles, false, 500);
                        if (disposed || w != WAIT_OBJECT_0)
                        {
                            CancelIo(h);
                            return false;
                        }
                        if (!GetOverlappedResult(h, pReadOv, out bytesRead, false))
                        {
                            if (!disposed) broken = true;
                            return false;
                        }
                    }
                    else
                    {
                        if (!disposed) broken = true;
                        return false;
                    }
                }

                if (bytesRead == 0)
                    return true;

                Marshal.Copy(pRxBuf, managedBuf, 0, (int)bytesRead);
                string text = Encoding.ASCII.GetString(managedBuf, 0, (int)bytesRead);
                Action<string> handler = DataReceived;
                if (handler != null)
                {
                    try { handler(text); }
                    catch { }
                }
            }
            return false;
        }

        // ═══ PORT ENUMERATION ═══════════════════════════════════════
        /// <summary>
        /// Reads active COM ports directly from HKLM\HARDWARE\DEVICEMAP\SERIALCOMM.
        /// </summary>
        public static string[] GetPortNames()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM"))
                {
                    if (key == null) return new string[0];
                    string[] names = key.GetValueNames();
                    var result = new List<string>(names.Length);
                    foreach (string name in names)
                    {
                        object val = key.GetValue(name);
                        if (val == null) continue;
                        string s = val.ToString().Trim('\0', ' ', '\t');
                        if (s.Length > 0) result.Add(s);
                    }
                    return result.ToArray();
                }
            }
            catch { return new string[0]; }
        }
    }
}
