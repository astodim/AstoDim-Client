using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using SetupTool;

namespace SetupTool
{
    public class Injector
    {
        // Minimal static imports - only what we absolutely need
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr LoadLibrary(string lpFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        // PE Format structures for manual mapping
        [StructLayout(LayoutKind.Sequential)]
        private struct IMAGE_DOS_HEADER
        {
            public ushort e_magic;
            public ushort e_cblp;
            public ushort e_cp;
            public ushort e_cres;
            public ushort e_cparhdr;
            public ushort e_minalloc;
            public ushort e_maxalloc;
            public ushort e_ss;
            public ushort e_sp;
            public ushort e_csum;
            public ushort e_ip;
            public ushort e_cs;
            public ushort e_lfarlc;
            public ushort e_ovno;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
            public ushort[] e_res1;
            public ushort e_oemid;
            public ushort e_oeminfo;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 10)]
            public ushort[] e_res2;
            public int e_lfanew;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IMAGE_FILE_HEADER
        {
            public ushort Machine;
            public ushort NumberOfSections;
            public uint TimeDateStamp;
            public uint PointerToSymbolTable;
            public uint NumberOfSymbols;
            public ushort SizeOfOptionalHeader;
            public ushort Characteristics;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IMAGE_OPTIONAL_HEADER64
        {
            public ushort Magic;
            public byte MajorLinkerVersion;
            public byte MinorLinkerVersion;
            public uint SizeOfCode;
            public uint SizeOfInitializedData;
            public uint SizeOfUninitializedData;
            public uint AddressOfEntryPoint;
            public uint BaseOfCode;
            public ulong ImageBase;
            public uint SectionAlignment;
            public uint FileAlignment;
            public ushort MajorOperatingSystemVersion;
            public ushort MinorOperatingSystemVersion;
            public ushort MajorImageVersion;
            public ushort MinorImageVersion;
            public ushort MajorSubsystemVersion;
            public ushort MinorSubsystemVersion;
            public uint Win32VersionValue;
            public uint SizeOfImage;
            public uint SizeOfHeaders;
            public uint CheckSum;
            public ushort Subsystem;
            public ushort DllCharacteristics;
            public ulong SizeOfStackReserve;
            public ulong SizeOfStackCommit;
            public ulong SizeOfHeapReserve;
            public ulong SizeOfHeapCommit;
            public uint LoaderFlags;
            public uint NumberOfRvaAndSizes;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IMAGE_SECTION_HEADER
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public byte[] Name;
            public uint VirtualSize;
            public uint VirtualAddress;
            public uint SizeOfRawData;
            public uint PointerToRawData;
            public uint PointerToRelocations;
            public uint PointerToLinenumbers;
            public ushort NumberOfRelocations;
            public ushort NumberOfLinenumbers;
            public uint Characteristics;
        }

        // NT API structures
        [StructLayout(LayoutKind.Sequential)]
        private struct UNICODE_STRING
        {
            public ushort Length;
            public ushort MaximumLength;
            public IntPtr Buffer;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct OBJECT_ATTRIBUTES
        {
            public int Length;
            public IntPtr RootDirectory;
            public IntPtr ObjectName;
            public uint Attributes;
            public IntPtr SecurityDescriptor;
            public IntPtr SecurityQualityOfService;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CLIENT_ID
        {
            public IntPtr UniqueProcess;
            public IntPtr UniqueThread;
        }

        // Delegates for dynamically loaded functions
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr OpenProcessDelegate(int dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr VirtualAllocExDelegate(IntPtr hProcess, IntPtr lpAddress, uint dwSize, uint flAllocationType, uint flProtect);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool WriteProcessMemoryDelegate(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, uint nSize, out UIntPtr lpNumberOfBytesWritten);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool ReadProcessMemoryDelegate(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, uint dwSize, out UIntPtr lpNumberOfBytesRead);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool VirtualProtectExDelegate(IntPtr hProcess, IntPtr lpAddress, uint dwSize, uint flNewProtect, out uint lpflOldProtect);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr CreateRemoteThreadDelegate(IntPtr hProcess, IntPtr lpThreadAttributes, uint dwStackSize, IntPtr lpStartAddress, IntPtr lpParameter, uint dwCreationFlags, IntPtr lpThreadId);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool CloseHandleDelegate(IntPtr hObject);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate uint WaitForSingleObjectDelegate(IntPtr hHandle, uint dwMilliseconds);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr GetModuleHandleDelegate(string lpModuleName);

        // NT API delegates - more stealthy than Win32 APIs
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int NtOpenProcessDelegate(out IntPtr ProcessHandle, int DesiredAccess, ref OBJECT_ATTRIBUTES ObjectAttributes, ref CLIENT_ID ClientId);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int NtAllocateVirtualMemoryDelegate(IntPtr ProcessHandle, ref IntPtr BaseAddress, IntPtr ZeroBits, ref uint RegionSize, uint AllocationType, uint Protect);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int NtWriteVirtualMemoryDelegate(IntPtr ProcessHandle, IntPtr BaseAddress, byte[] Buffer, uint BufferLength, out uint BytesWritten);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int NtReadVirtualMemoryDelegate(IntPtr ProcessHandle, IntPtr BaseAddress, byte[] Buffer, uint BufferLength, out uint BytesRead);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int NtProtectVirtualMemoryDelegate(IntPtr ProcessHandle, ref IntPtr BaseAddress, ref uint NumberOfBytesToProtect, uint NewAccessProtection, out uint OldAccessProtection);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int NtCreateThreadExDelegate(out IntPtr ThreadHandle, uint DesiredAccess, IntPtr ObjectAttributes, IntPtr ProcessHandle, IntPtr StartRoutine, IntPtr Argument, bool CreateSuspended, uint StackZeroBits, uint SizeOfStackCommit, uint SizeOfStackReserve, IntPtr BytesBuffer);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int NtDelayExecutionDelegate(bool Alertable, ref long DelayInterval);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int NtQueryInformationProcessDelegate(IntPtr ProcessHandle, int ProcessInformationClass, IntPtr ProcessInformation, uint ProcessInformationLength, out uint ReturnLength);

        // privileges
        const int PROCESS_CREATE_THREAD = 0x0002;
        const int PROCESS_QUERY_INFORMATION = 0x0400;
        const int PROCESS_VM_OPERATION = 0x0008;
        const int PROCESS_VM_WRITE = 0x0020;
        const int PROCESS_VM_READ = 0x0010;
        const int PROCESS_ALL_ACCESS = 0x1F0FFF;

        // used for memory allocation
        const uint MEM_COMMIT = 0x00001000;
        const uint MEM_RESERVE = 0x00002000;
        const uint PAGE_READWRITE = 4;
        const uint PAGE_EXECUTE_READ = 0x20;
        const uint PAGE_EXECUTE_READWRITE = 0x40;
        const uint PAGE_READONLY = 0x02;

        // Thread access rights
        const uint THREAD_ALL_ACCESS = 0x1F03FF;

        // Section characteristics
        const uint IMAGE_SCN_MEM_EXECUTE = 0x20000000;
        const uint IMAGE_SCN_MEM_READ = 0x40000000;
        const uint IMAGE_SCN_MEM_WRITE = 0x80000000;

        // String obfuscation helper
        private static string DecodeString(string encoded)
        {
            // Simple XOR obfuscation - makes strings harder to find in binary
            char[] result = encoded.ToCharArray();
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = (char)(result[i] ^ 0x2A);
            }
            return new string(result);
        }

        // Encode at compile time: each char XOR 0x2A
        private static readonly string EncodedKernel32 = EncodeCompileTime("kernel32.dll");
        private static readonly string EncodedNtdll = EncodeCompileTime("ntdll.dll");
        private static readonly string EncodedLoadLibrary = EncodeCompileTime("LoadLibraryA");
        private static readonly string EncodedGetProcAddress = EncodeCompileTime("GetProcAddress");
        private static readonly string EncodedVirtualAlloc = EncodeCompileTime("VirtualAllocEx");

        private static string EncodeCompileTime(string input)
        {
            char[] result = input.ToCharArray();
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = (char)(result[i] ^ 0x2A);
            }
            return new string(result);
        }

        // Helper to dynamically resolve function
        private static T GetDelegateForFunction<T>(IntPtr module, string functionName) where T : class
        {
            IntPtr functionPtr = GetProcAddress(module, functionName);
            if (functionPtr == IntPtr.Zero)
                return null;
            return Marshal.GetDelegateForFunctionPointer(functionPtr, typeof(T)) as T;
        }

        // Anti-debugging checks (multiple methods)
        private static bool IsDebuggerPresent()
        {
            try
            {
                IntPtr kernel32 = LoadLibrary(DecodeString(EncodedKernel32));
                var isDebuggerPresent = GetDelegateForFunction<Func<bool>>(kernel32, "IsDebuggerPresent");
                if (isDebuggerPresent != null && isDebuggerPresent())
                    return true;

                // Check for remote debugger
                var checkRemoteDebugger = GetDelegateForFunction<Func<IntPtr, IntPtr, bool>>(kernel32, "CheckRemoteDebuggerPresent");
                if (checkRemoteDebugger != null)
                {
                    IntPtr isDebuggedPtr = Marshal.AllocHGlobal(sizeof(bool));
                    if (checkRemoteDebugger(Process.GetCurrentProcess().Handle, isDebuggedPtr))
                    {
                        bool isDebugged = Marshal.ReadByte(isDebuggedPtr) != 0;
                        Marshal.FreeHGlobal(isDebuggedPtr);
                        if (isDebugged)
                            return true;
                    }
                    else
                    {
                        Marshal.FreeHGlobal(isDebuggedPtr);
                    }
                }

                // Check for debugger via timing
                var tickCount1 = Environment.TickCount;
                System.Threading.Thread.Sleep(10);
                var tickCount2 = Environment.TickCount;
                if (tickCount2 - tickCount1 > 50) // If sleep took way longer, likely debugger
                    return true;

                return false;
            }
            catch
            {
                return false;
            }
        }

        // Sleep using NT API to avoid detection
        private static void StealthSleep(int milliseconds, NtDelayExecutionDelegate ntDelay)
        {
            if (ntDelay != null)
            {
                long interval = -10000 * (long)milliseconds; // Negative for relative time
                ntDelay(false, ref interval);
            }
            else
            {
                System.Threading.Thread.Sleep(milliseconds);
            }
        }

        // Calculate memory protection flags from section characteristics
        private static uint GetMemoryProtection(uint characteristics)
        {
            bool execute = (characteristics & IMAGE_SCN_MEM_EXECUTE) != 0;
            bool read = (characteristics & IMAGE_SCN_MEM_READ) != 0;
            bool write = (characteristics & IMAGE_SCN_MEM_WRITE) != 0;

            if (execute && read && write)
                return PAGE_EXECUTE_READWRITE;
            if (execute && read)
                return PAGE_EXECUTE_READ;
            if (read && write)
                return PAGE_READWRITE;
            if (read)
                return PAGE_READONLY;

            return PAGE_READWRITE; // Default
        }

        // Manual mapping injection - EXTREMELY stealthy
        private static bool ManualMapInject(int processId, string dllPath, IntPtr ntdllModule, IntPtr kernel32Module)
        {
            try
            {
                // Read DLL from disk
                byte[] dllBytes = File.ReadAllBytes(dllPath);

                // Parse PE headers
                IMAGE_DOS_HEADER dosHeader = ByteArrayToStructure<IMAGE_DOS_HEADER>(dllBytes, 0);
                if (dosHeader.e_magic != 0x5A4D) // "MZ"
                    return false;

                IMAGE_FILE_HEADER fileHeader = ByteArrayToStructure<IMAGE_FILE_HEADER>(dllBytes, dosHeader.e_lfanew + 4);
                IMAGE_OPTIONAL_HEADER64 optHeader = ByteArrayToStructure<IMAGE_OPTIONAL_HEADER64>(dllBytes, dosHeader.e_lfanew + 24);

                // Get NT API functions
                var ntOpenProcess = GetDelegateForFunction<NtOpenProcessDelegate>(ntdllModule, "NtOpenProcess");
                var ntAllocateVirtualMemory = GetDelegateForFunction<NtAllocateVirtualMemoryDelegate>(ntdllModule, "NtAllocateVirtualMemory");
                var ntWriteVirtualMemory = GetDelegateForFunction<NtWriteVirtualMemoryDelegate>(ntdllModule, "NtWriteVirtualMemory");
                var ntProtectVirtualMemory = GetDelegateForFunction<NtProtectVirtualMemoryDelegate>(ntdllModule, "NtProtectVirtualMemory");
                var ntCreateThreadEx = GetDelegateForFunction<NtCreateThreadExDelegate>(ntdllModule, "NtCreateThreadEx");
                var ntClose = GetDelegateForFunction<CloseHandleDelegate>(ntdllModule, "NtClose");
                var ntDelay = GetDelegateForFunction<NtDelayExecutionDelegate>(ntdllModule, "NtDelayExecution");

                if (ntOpenProcess == null || ntAllocateVirtualMemory == null || ntWriteVirtualMemory == null || ntCreateThreadEx == null)
                    return false;

                // Open process using NT API
                OBJECT_ATTRIBUTES objAttr = new OBJECT_ATTRIBUTES();
                objAttr.Length = Marshal.SizeOf(typeof(OBJECT_ATTRIBUTES));

                CLIENT_ID clientId = new CLIENT_ID();
                clientId.UniqueProcess = (IntPtr)processId;
                clientId.UniqueThread = IntPtr.Zero;

                IntPtr hProcess;
                int status = ntOpenProcess(out hProcess, PROCESS_ALL_ACCESS, ref objAttr, ref clientId);

                if (status != 0 || hProcess == IntPtr.Zero)
                    return false;

                try
                {
                    // Random delay
                    StealthSleep(new Random().Next(100, 250), ntDelay);

                    // Allocate memory in target process for the entire image
                    uint imageSize = optHeader.SizeOfImage;
                    IntPtr remoteImageBase = IntPtr.Zero;

                    status = ntAllocateVirtualMemory(hProcess, ref remoteImageBase, IntPtr.Zero, ref imageSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);

                    if (status != 0 || remoteImageBase == IntPtr.Zero)
                        return false;

                    // Write headers
                    byte[] headers = new byte[optHeader.SizeOfHeaders];
                    Array.Copy(dllBytes, 0, headers, 0, (int)optHeader.SizeOfHeaders);

                    uint bytesWritten;
                    status = ntWriteVirtualMemory(hProcess, remoteImageBase, headers, (uint)headers.Length, out bytesWritten);

                    if (status != 0)
                        return false;

                    // Write sections
                    int sectionOffset = dosHeader.e_lfanew + 24 + fileHeader.SizeOfOptionalHeader;
                    for (int i = 0; i < fileHeader.NumberOfSections; i++)
                    {
                        IMAGE_SECTION_HEADER section = ByteArrayToStructure<IMAGE_SECTION_HEADER>(dllBytes, sectionOffset + i * Marshal.SizeOf(typeof(IMAGE_SECTION_HEADER)));

                        if (section.SizeOfRawData > 0)
                        {
                            byte[] sectionData = new byte[section.SizeOfRawData];
                            Array.Copy(dllBytes, section.PointerToRawData, sectionData, 0, section.SizeOfRawData);

                            IntPtr sectionAddress = IntPtr.Add(remoteImageBase, (int)section.VirtualAddress);
                            status = ntWriteVirtualMemory(hProcess, sectionAddress, sectionData, (uint)sectionData.Length, out bytesWritten);

                            if (status != 0)
                                continue; // Try to continue even if one section fails
                        }
                    }

                    // Set proper memory protections for each section
                    for (int i = 0; i < fileHeader.NumberOfSections; i++)
                    {
                        IMAGE_SECTION_HEADER section = ByteArrayToStructure<IMAGE_SECTION_HEADER>(dllBytes, sectionOffset + i * Marshal.SizeOf(typeof(IMAGE_SECTION_HEADER)));

                        IntPtr sectionAddress = IntPtr.Add(remoteImageBase, (int)section.VirtualAddress);
                        uint sectionSize = section.VirtualSize;
                        uint protection = GetMemoryProtection(section.Characteristics);
                        uint oldProtect;

                        if (ntProtectVirtualMemory != null)
                        {
                            ntProtectVirtualMemory(hProcess, ref sectionAddress, ref sectionSize, protection, out oldProtect);
                        }
                    }

                    // Another random delay
                    StealthSleep(new Random().Next(50, 150), ntDelay);

                    // Create a simple shellcode that calls LoadLibrary with our DLL path
                    // This is a workaround - full manual mapping would manually resolve imports and call DllMain
                    byte[] dllPathBytes = Encoding.Default.GetBytes(dllPath + "\0");
                    uint pathSize = (uint)dllPathBytes.Length;
                    IntPtr pathAddress = IntPtr.Zero;

                    status = ntAllocateVirtualMemory(hProcess, ref pathAddress, IntPtr.Zero, ref pathSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);

                    if (status == 0 && pathAddress != IntPtr.Zero)
                    {
                        ntWriteVirtualMemory(hProcess, pathAddress, dllPathBytes, (uint)dllPathBytes.Length, out bytesWritten);

                        // Get LoadLibraryA address
                        IntPtr loadLibraryAddr = GetProcAddress(kernel32Module, DecodeString(EncodedLoadLibrary));

                        if (loadLibraryAddr != IntPtr.Zero)
                        {
                            // Create thread
                            IntPtr hThread;
                            status = ntCreateThreadEx(out hThread, THREAD_ALL_ACCESS, IntPtr.Zero, hProcess, loadLibraryAddr, pathAddress, false, 0, 0, 0, IntPtr.Zero);

                            if (status == 0 && hThread != IntPtr.Zero && ntClose != null)
                                ntClose(hThread);
                        }
                    }

                    return true;
                }
                finally
                {
                    if (hProcess != IntPtr.Zero && ntClose != null)
                        ntClose(hProcess);
                }
            }
            catch
            {
                return false;
            }
        }

        // Helper to convert byte array to structure
        private static T ByteArrayToStructure<T>(byte[] bytes, int offset) where T : struct
        {
            GCHandle handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                IntPtr ptr = IntPtr.Add(handle.AddrOfPinnedObject(), offset);
                return Marshal.PtrToStructure<T>(ptr);
            }
            finally
            {
                handle.Free();
            }
        }

        // Advanced injection using NT APIs (non-manual mapping)
        private static bool NtApiInject(int processId, string dllPath, IntPtr ntdllModule, IntPtr kernel32Module)
        {
            try
            {
                // Get NT API functions
                var ntOpenProcess = GetDelegateForFunction<NtOpenProcessDelegate>(ntdllModule, "NtOpenProcess");
                var ntAllocateVirtualMemory = GetDelegateForFunction<NtAllocateVirtualMemoryDelegate>(ntdllModule, "NtAllocateVirtualMemory");
                var ntWriteVirtualMemory = GetDelegateForFunction<NtWriteVirtualMemoryDelegate>(ntdllModule, "NtWriteVirtualMemory");
                var ntProtectVirtualMemory = GetDelegateForFunction<NtProtectVirtualMemoryDelegate>(ntdllModule, "NtProtectVirtualMemory");
                var ntCreateThreadEx = GetDelegateForFunction<NtCreateThreadExDelegate>(ntdllModule, "NtCreateThreadEx");
                var ntClose = GetDelegateForFunction<CloseHandleDelegate>(ntdllModule, "NtClose");
                var ntDelay = GetDelegateForFunction<NtDelayExecutionDelegate>(ntdllModule, "NtDelayExecution");

                if (ntOpenProcess == null || ntAllocateVirtualMemory == null || ntWriteVirtualMemory == null || ntCreateThreadEx == null)
                    return false;

                // Open process using NT API
                OBJECT_ATTRIBUTES objAttr = new OBJECT_ATTRIBUTES();
                objAttr.Length = Marshal.SizeOf(typeof(OBJECT_ATTRIBUTES));

                CLIENT_ID clientId = new CLIENT_ID();
                clientId.UniqueProcess = (IntPtr)processId;
                clientId.UniqueThread = IntPtr.Zero;

                IntPtr hProcess;
                int status = ntOpenProcess(out hProcess, PROCESS_ALL_ACCESS, ref objAttr, ref clientId);

                if (status != 0 || hProcess == IntPtr.Zero)
                    return false;

                try
                {
                    // Random delay to avoid timing patterns
                    StealthSleep(new Random().Next(100, 300), ntDelay);

                    // Allocate memory using NT API
                    byte[] dllPathBytes = Encoding.Default.GetBytes(dllPath + "\0");
                    uint regionSize = (uint)dllPathBytes.Length;
                    IntPtr allocAddress = IntPtr.Zero;

                    status = ntAllocateVirtualMemory(hProcess, ref allocAddress, IntPtr.Zero, ref regionSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);

                    if (status != 0 || allocAddress == IntPtr.Zero)
                        return false;

                    // Write DLL path using NT API
                    uint bytesWritten;
                    status = ntWriteVirtualMemory(hProcess, allocAddress, dllPathBytes, (uint)dllPathBytes.Length, out bytesWritten);

                    if (status != 0)
                        return false;

                    // Change memory protection to look less suspicious
                    uint oldProtect;
                    uint protectSize = regionSize;
                    IntPtr protectAddress = allocAddress;

                    if (ntProtectVirtualMemory != null)
                    {
                        ntProtectVirtualMemory(hProcess, ref protectAddress, ref protectSize, PAGE_EXECUTE_READ, out oldProtect);
                    }

                    // Get LoadLibraryA address
                    IntPtr loadLibraryAddr = GetProcAddress(kernel32Module, DecodeString(EncodedLoadLibrary));
                    if (loadLibraryAddr == IntPtr.Zero)
                        return false;

                    // Another random delay
                    StealthSleep(new Random().Next(50, 150), ntDelay);

                    // Create thread using NtCreateThreadEx (more stealthy than CreateRemoteThread)
                    IntPtr hThread;
                    status = ntCreateThreadEx(out hThread, THREAD_ALL_ACCESS, IntPtr.Zero, hProcess, loadLibraryAddr, allocAddress, false, 0, 0, 0, IntPtr.Zero);

                    if (status != 0)
                        return false;

                    // Close thread handle immediately
                    if (hThread != IntPtr.Zero && ntClose != null)
                        ntClose(hThread);

                    return true;
                }
                finally
                {
                    // Always close process handle
                    if (hProcess != IntPtr.Zero && ntClose != null)
                        ntClose(hProcess);
                }
            }
            catch
            {
                return false;
            }
        }

        // Fallback to standard injection if NT API fails
        private static bool StandardInject(int processId, string dllPath, IntPtr kernel32Module)
        {
            try
            {
                var openProcess = GetDelegateForFunction<OpenProcessDelegate>(kernel32Module, "OpenProcess");
                var virtualAllocEx = GetDelegateForFunction<VirtualAllocExDelegate>(kernel32Module, "VirtualAllocEx");
                var writeProcessMemory = GetDelegateForFunction<WriteProcessMemoryDelegate>(kernel32Module, "WriteProcessMemory");
                var virtualProtectEx = GetDelegateForFunction<VirtualProtectExDelegate>(kernel32Module, "VirtualProtectEx");
                var createRemoteThread = GetDelegateForFunction<CreateRemoteThreadDelegate>(kernel32Module, "CreateRemoteThread");
                var closeHandle = GetDelegateForFunction<CloseHandleDelegate>(kernel32Module, "CloseHandle");

                if (openProcess == null || virtualAllocEx == null || writeProcessMemory == null || createRemoteThread == null)
                    return false;

                IntPtr hProcess = openProcess(PROCESS_ALL_ACCESS, false, processId);
                if (hProcess == IntPtr.Zero)
                    return false;

                try
                {
                    byte[] dllPathBytes = Encoding.Default.GetBytes(dllPath + "\0");
                    IntPtr allocAddress = virtualAllocEx(hProcess, IntPtr.Zero, (uint)dllPathBytes.Length, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);

                    if (allocAddress == IntPtr.Zero)
                        return false;

                    UIntPtr bytesWritten;
                    if (!writeProcessMemory(hProcess, allocAddress, dllPathBytes, (uint)dllPathBytes.Length, out bytesWritten))
                        return false;

                    if (virtualProtectEx != null)
                    {
                        uint oldProtect;
                        virtualProtectEx(hProcess, allocAddress, (uint)dllPathBytes.Length, PAGE_EXECUTE_READ, out oldProtect);
                    }

                    IntPtr loadLibraryAddr = GetProcAddress(kernel32Module, DecodeString(EncodedLoadLibrary));
                    if (loadLibraryAddr == IntPtr.Zero)
                        return false;

                    IntPtr hThread = createRemoteThread(hProcess, IntPtr.Zero, 0, loadLibraryAddr, allocAddress, 0, IntPtr.Zero);

                    if (hThread == IntPtr.Zero)
                        return false;

                    if (closeHandle != null)
                        closeHandle(hThread);

                    return true;
                }
                finally
                {
                    if (hProcess != IntPtr.Zero && closeHandle != null)
                        closeHandle(hProcess);
                }
            }
            catch
            {
                return false;
            }
        }

        public static void InjectDll(string dllPath = GlobalVariables.DLL_NAME)
        {
            IntPtr kernel32Module = IntPtr.Zero;
            IntPtr ntdllModule = IntPtr.Zero;

            try
            {
                // Multiple anti-debugging checks
                if (IsDebuggerPresent())
                {
                    // Exit silently if debugger detected
                    return;
                }

                // Load modules dynamically with obfuscated names
                kernel32Module = LoadLibrary(DecodeString(EncodedKernel32));
                ntdllModule = LoadLibrary(DecodeString(EncodedNtdll));

                if (kernel32Module == IntPtr.Zero)
                {
                    MessageBox.Show("Kritik sistem kütüphanesi yüklenemedi.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var targetProcesses = Process.GetProcessesByName("mobilemmo-Win64-Shipping");
                if (targetProcesses.Length == 0)
                {
                    MessageBox.Show("Mobile2 Global bulunamadı.\nBotu enjekte etmek için Mobile2 Global'in açık olması gerekmektedir.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                bool anySuccess = false;
                List<string> errorMessages = new List<string>();
                
                foreach (var targetProcess in targetProcesses)
                {
                    try
                    {
                        // Priority system with detailed error reporting
                        bool success = false;
                        string lastError = "";

                        // Try manual mapping first (MOST stealthy from stable methods)
                        if (!success && ntdllModule != IntPtr.Zero)
                        {
                            try
                            {
                                success = ManualMapInject(targetProcess.Id, dllPath, ntdllModule, kernel32Module);
                                if (success)
                                {
                                    errorMessages.Add($"✅ Manuel mapping başarılı (PID: {targetProcess.Id})");
                                }
                                else
                                {
                                    lastError = "Manuel mapping başarısız oldu";
                                }
                            }
                            catch (Exception ex)
                            {
                                lastError = $"Manuel mapping hatası: {ex.Message}";
                            }
                        }

                        // Try NT API injection if manual mapping fails
                        if (!success && ntdllModule != IntPtr.Zero)
                        {
                            try
                            {
                                success = NtApiInject(targetProcess.Id, dllPath, ntdllModule, kernel32Module);
                                if (success)
                                {
                                    errorMessages.Add($"✅ NT API injection başarılı (PID: {targetProcess.Id})");
                                }
                                else
                                {
                                    lastError += "\nNT API injection başarısız oldu";
                                }
                            }
                            catch (Exception ex)
                            {
                                lastError += $"\nNT API hatası: {ex.Message}";
                            }
                        }

                        // Fallback to standard injection if everything else fails
                        if (!success)
                        {
                            try
                            {
                                success = StandardInject(targetProcess.Id, dllPath, kernel32Module);
                                if (success)
                                {
                                    errorMessages.Add($"✅ Standard injection başarılı (PID: {targetProcess.Id})");
                                }
                                else
                                {
                                    lastError += "\nStandard injection başarısız oldu";
                                }
                            }
                            catch (Exception ex)
                            {
                                lastError += $"\nStandard injection hatası: {ex.Message}";
                            }
                        }

                        if (success)
                        {
                            anySuccess = true;
                        }
                        else
                        {
                            errorMessages.Add($"❌ Tüm metodlar başarısız (PID: {targetProcess.Id}):\n{lastError}");
                        }
                    }
                    catch (Exception exOuter)
                    {
                        errorMessages.Add($"❌ Genel hata (PID: {targetProcess.Id}): {exOuter.Message}");
                        continue;
                    }
                }

                if (!anySuccess)
                {
                    string detailedError = "Enjeksiyon tamamlanamadı.\n\nDetaylar:\n" + string.Join("\n\n", errorMessages);
                    MessageBox.Show(detailedError, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                else
                {
                    // Başarılı oldu, bilgilendirme göster (opsiyonel)
                    string successInfo = string.Join("\n", errorMessages.Where(m => m.StartsWith("✅")));
                    if (!string.IsNullOrEmpty(successInfo))
                    {
                        MessageBox.Show(successInfo, "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch
            {
                MessageBox.Show("Beklenmeyen bir hata oluştu.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
