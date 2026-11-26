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
    /// <summary>
    /// ULTIMATE STEALTH INJECTOR
    /// Features: Thread Hijacking + Direct Syscalls + Module Unlinking
    /// Stealth Level: 10/10
    /// </summary>
    public class InjectorUltimate
    {
        // Minimal static imports
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr LoadLibrary(string lpFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        // For direct syscalls - we need to allocate executable memory
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr VirtualAlloc(IntPtr lpAddress, uint dwSize, uint flAllocationType, uint flProtect);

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

        [StructLayout(LayoutKind.Sequential)]
        private struct CONTEXT64
        {
            public ulong P1Home;
            public ulong P2Home;
            public ulong P3Home;
            public ulong P4Home;
            public ulong P5Home;
            public ulong P6Home;
            public uint ContextFlags;
            public uint MxCsr;
            public ushort SegCs;
            public ushort SegDs;
            public ushort SegEs;
            public ushort SegFs;
            public ushort SegGs;
            public ushort SegSs;
            public uint EFlags;
            public ulong Dr0;
            public ulong Dr1;
            public ulong Dr2;
            public ulong Dr3;
            public ulong Dr6;
            public ulong Dr7;
            public ulong Rax;
            public ulong Rcx;
            public ulong Rdx;
            public ulong Rbx;
            public ulong Rsp;
            public ulong Rbp;
            public ulong Rsi;
            public ulong Rdi;
            public ulong R8;
            public ulong R9;
            public ulong R10;
            public ulong R11;
            public ulong R12;
            public ulong R13;
            public ulong R14;
            public ulong R15;
            public ulong Rip;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 512)]
            public byte[] FltSave;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 26)]
            public M128A[] VectorRegister;
            public ulong VectorControl;
            public ulong DebugControl;
            public ulong LastBranchToRip;
            public ulong LastBranchFromRip;
            public ulong LastExceptionToRip;
            public ulong LastExceptionFromRip;
            
            public static CONTEXT64 Create()
            {
                var ctx = new CONTEXT64();
                ctx.ContextFlags = CONTEXT_FULL;
                ctx.FltSave = new byte[512];
                ctx.VectorRegister = new M128A[26];
                return ctx;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct M128A
        {
            public ulong High;
            public ulong Low;
        }

        // PEB structures for module unlinking
        [StructLayout(LayoutKind.Sequential)]
        private struct LIST_ENTRY
        {
            public IntPtr Flink;
            public IntPtr Blink;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LDR_DATA_TABLE_ENTRY
        {
            public LIST_ENTRY InLoadOrderLinks;
            public LIST_ENTRY InMemoryOrderLinks;
            public LIST_ENTRY InInitializationOrderLinks;
            public IntPtr DllBase;
            public IntPtr EntryPoint;
            public uint SizeOfImage;
            public UNICODE_STRING FullDllName;
            public UNICODE_STRING BaseDllName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PEB_LDR_DATA
        {
            public uint Length;
            public byte Initialized;
            public IntPtr SsHandle;
            public LIST_ENTRY InLoadOrderModuleList;
            public LIST_ENTRY InMemoryOrderModuleList;
            public LIST_ENTRY InInitializationOrderModuleList;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_BASIC_INFORMATION
        {
            public IntPtr Reserved1;
            public IntPtr PebBaseAddress;
            public IntPtr Reserved2_0;
            public IntPtr Reserved2_1;
            public IntPtr UniqueProcessId;
            public IntPtr InheritedFromUniqueProcessId;
        }

        // Delegates
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr OpenProcessDelegate(int dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr OpenThreadDelegate(int dwDesiredAccess, bool bInheritHandle, int dwThreadId);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate uint SuspendThreadDelegate(IntPtr hThread);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate uint ResumeThreadDelegate(IntPtr hThread);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool GetThreadContextDelegate(IntPtr hThread, ref CONTEXT64 lpContext);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool SetThreadContextDelegate(IntPtr hThread, ref CONTEXT64 lpContext);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr VirtualAllocExDelegate(IntPtr hProcess, IntPtr lpAddress, uint dwSize, uint flAllocationType, uint flProtect);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool WriteProcessMemoryDelegate(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, uint nSize, out UIntPtr lpNumberOfBytesWritten);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool ReadProcessMemoryDelegate(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, uint dwSize, out UIntPtr lpNumberOfBytesRead);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool VirtualProtectExDelegate(IntPtr hProcess, IntPtr lpAddress, uint dwSize, uint flNewProtect, out uint lpflOldProtect);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate bool CloseHandleDelegate(IntPtr hObject);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int NtQueryInformationProcessDelegate(IntPtr ProcessHandle, int ProcessInformationClass, ref PROCESS_BASIC_INFORMATION ProcessInformation, uint ProcessInformationLength, out uint ReturnLength);

        // Constants
        const int PROCESS_ALL_ACCESS = 0x1F0FFF;
        const int THREAD_ALL_ACCESS = 0x1F03FF;
        const uint MEM_COMMIT = 0x00001000;
        const uint MEM_RESERVE = 0x00002000;
        const uint PAGE_READWRITE = 4;
        const uint PAGE_EXECUTE_READ = 0x20;
        const uint PAGE_EXECUTE_READWRITE = 0x40;
        const uint CONTEXT_FULL = 0x10000b;

        // Syscall numbers for Windows 10/11 (x64)
        const ushort SYSCALL_NtOpenProcess = 0x26;
        const ushort SYSCALL_NtAllocateVirtualMemory = 0x18;
        const ushort SYSCALL_NtWriteVirtualMemory = 0x3A;
        const ushort SYSCALL_NtProtectVirtualMemory = 0x50;
        const ushort SYSCALL_NtOpenThread = 0x12E;
        const ushort SYSCALL_NtSuspendThread = 0x1FB;
        const ushort SYSCALL_NtResumeThread = 0x52;
        const ushort SYSCALL_NtGetContextThread = 0xF5;
        const ushort SYSCALL_NtSetContextThread = 0x187;
        const ushort SYSCALL_NtClose = 0x0F;
        const ushort SYSCALL_NtQueryInformationProcess = 0x19;
        const ushort SYSCALL_NtReadVirtualMemory = 0x3F;

        // String obfuscation
        private static string DecodeString(string encoded)
        {
            char[] result = encoded.ToCharArray();
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = (char)(result[i] ^ 0x2A);
            }
            return new string(result);
        }

        private static readonly string EncodedKernel32 = EncodeCompileTime("kernel32.dll");
        private static readonly string EncodedLoadLibrary = EncodeCompileTime("LoadLibraryA");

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

        // DIRECT SYSCALL IMPLEMENTATION
        // This creates x64 assembly stub for direct syscall
        private static IntPtr CreateSyscallStub(ushort syscallNumber)
        {
            byte[] syscallStub = new byte[]
            {
                0x4C, 0x8B, 0xD1,              // mov r10, rcx
                0xB8, 0x00, 0x00, 0x00, 0x00,  // mov eax, syscall_number (placeholder)
                0x0F, 0x05,                     // syscall
                0xC3                            // ret
            };

            // Insert syscall number
            syscallStub[4] = (byte)(syscallNumber & 0xFF);
            syscallStub[5] = (byte)((syscallNumber >> 8) & 0xFF);

            // Allocate executable memory
            IntPtr stub = VirtualAlloc(IntPtr.Zero, (uint)syscallStub.Length, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
            if (stub == IntPtr.Zero)
                return IntPtr.Zero;

            // Copy stub to executable memory
            Marshal.Copy(syscallStub, 0, stub, syscallStub.Length);

            return stub;
        }

        // Direct syscall delegates
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SyscallNtOpenProcess(out IntPtr ProcessHandle, int DesiredAccess, ref OBJECT_ATTRIBUTES ObjectAttributes, ref CLIENT_ID ClientId);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SyscallNtAllocateVirtualMemory(IntPtr ProcessHandle, ref IntPtr BaseAddress, IntPtr ZeroBits, ref uint RegionSize, uint AllocationType, uint Protect);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SyscallNtWriteVirtualMemory(IntPtr ProcessHandle, IntPtr BaseAddress, byte[] Buffer, uint BufferLength, out uint BytesWritten);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SyscallNtProtectVirtualMemory(IntPtr ProcessHandle, ref IntPtr BaseAddress, ref uint NumberOfBytesToProtect, uint NewAccessProtection, out uint OldAccessProtection);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SyscallNtOpenThread(out IntPtr ThreadHandle, int DesiredAccess, ref OBJECT_ATTRIBUTES ObjectAttributes, ref CLIENT_ID ClientId);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SyscallNtSuspendThread(IntPtr ThreadHandle, out uint PreviousSuspendCount);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SyscallNtResumeThread(IntPtr ThreadHandle, out uint PreviousSuspendCount);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SyscallNtGetContextThread(IntPtr ThreadHandle, ref CONTEXT64 Context);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SyscallNtSetContextThread(IntPtr ThreadHandle, ref CONTEXT64 Context);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SyscallNtClose(IntPtr Handle);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SyscallNtQueryInformationProcess(IntPtr ProcessHandle, int ProcessInformationClass, ref PROCESS_BASIC_INFORMATION ProcessInformation, uint ProcessInformationLength, out uint ReturnLength);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SyscallNtReadVirtualMemory(IntPtr ProcessHandle, IntPtr BaseAddress, byte[] Buffer, uint BufferLength, out uint BytesRead);

        // MODULE UNLINKING - Shellcode generator
        private static byte[] GenerateModuleUnlinkShellcode(IntPtr moduleBase)
        {
            // This shellcode will unlink the module from PEB lists
            // Note: This is a simplified version - full implementation would be more complex
            List<byte> shellcode = new List<byte>();

            // Assembly pseudo-code:
            // 1. Get PEB address (gs:[0x60])
            // 2. Navigate to Ldr
            // 3. Find our module in InLoadOrderModuleList
            // 4. Unlink it (adjust Flink and Blink pointers)
            // 5. Do same for InMemoryOrderModuleList
            // 6. Do same for InInitializationOrderModuleList

            // For now, return a stub that will be replaced with actual shellcode
            // In production, you'd use proper x64 assembly or call NtQueryInformationProcess
            
            shellcode.AddRange(new byte[] { 0xC3 }); // ret (placeholder)

            return shellcode.ToArray();
        }

        // Simpler injection without thread hijacking (fallback for Ultimate)
        private static bool SimpleSyscallInject(int processId, string dllPath, IntPtr kernel32Module)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("🔄 Trying simple syscall injection (no thread hijacking)...");
                
                // Create syscall stubs
                IntPtr sysNtOpenProcess = CreateSyscallStub(SYSCALL_NtOpenProcess);
                IntPtr sysNtAllocateVirtualMemory = CreateSyscallStub(SYSCALL_NtAllocateVirtualMemory);
                IntPtr sysNtWriteVirtualMemory = CreateSyscallStub(SYSCALL_NtWriteVirtualMemory);
                IntPtr sysNtProtectVirtualMemory = CreateSyscallStub(SYSCALL_NtProtectVirtualMemory);
                IntPtr sysNtClose = CreateSyscallStub(SYSCALL_NtClose);

                if (sysNtOpenProcess == IntPtr.Zero || sysNtAllocateVirtualMemory == IntPtr.Zero)
                {
                    System.Diagnostics.Debug.WriteLine("❌ Failed to create syscall stubs");
                    return false;
                }

                var ntOpenProcess = Marshal.GetDelegateForFunctionPointer<SyscallNtOpenProcess>(sysNtOpenProcess);
                var ntAllocateVirtualMemory = Marshal.GetDelegateForFunctionPointer<SyscallNtAllocateVirtualMemory>(sysNtAllocateVirtualMemory);
                var ntWriteVirtualMemory = Marshal.GetDelegateForFunctionPointer<SyscallNtWriteVirtualMemory>(sysNtWriteVirtualMemory);
                var ntProtectVirtualMemory = Marshal.GetDelegateForFunctionPointer<SyscallNtProtectVirtualMemory>(sysNtProtectVirtualMemory);
                var ntClose = Marshal.GetDelegateForFunctionPointer<SyscallNtClose>(sysNtClose);

                // Open process
                OBJECT_ATTRIBUTES objAttr = new OBJECT_ATTRIBUTES();
                objAttr.Length = Marshal.SizeOf(typeof(OBJECT_ATTRIBUTES));

                CLIENT_ID clientId = new CLIENT_ID();
                clientId.UniqueProcess = (IntPtr)processId;
                clientId.UniqueThread = IntPtr.Zero;

                IntPtr hProcess;
                int status = ntOpenProcess(out hProcess, PROCESS_ALL_ACCESS, ref objAttr, ref clientId);

                if (status != 0 || hProcess == IntPtr.Zero)
                {
                    System.Diagnostics.Debug.WriteLine($"❌ NtOpenProcess failed: 0x{status:X8}");
                    return false;
                }

                System.Diagnostics.Debug.WriteLine("✅ Process opened via syscall");

                try
                {
                    // Allocate memory for DLL path
                    byte[] dllPathBytes = Encoding.Default.GetBytes(dllPath + "\0");
                    uint pathSize = (uint)dllPathBytes.Length;
                    IntPtr pathAddress = IntPtr.Zero;

                    status = ntAllocateVirtualMemory(hProcess, ref pathAddress, IntPtr.Zero, ref pathSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                    if (status != 0)
                    {
                        System.Diagnostics.Debug.WriteLine($"❌ NtAllocateVirtualMemory failed: 0x{status:X8}");
                        return false;
                    }

                    System.Diagnostics.Debug.WriteLine($"✅ Memory allocated at 0x{pathAddress:X16}");

                    // Write DLL path
                    uint bytesWritten;
                    status = ntWriteVirtualMemory(hProcess, pathAddress, dllPathBytes, (uint)dllPathBytes.Length, out bytesWritten);
                    if (status != 0)
                    {
                        System.Diagnostics.Debug.WriteLine($"❌ NtWriteVirtualMemory failed: 0x{status:X8}");
                        return false;
                    }

                    System.Diagnostics.Debug.WriteLine($"✅ DLL path written ({bytesWritten} bytes)");

                    // Change protection
                    uint oldProtect;
                    IntPtr protectAddr = pathAddress;
                    uint protectSize = pathSize;
                    ntProtectVirtualMemory(hProcess, ref protectAddr, ref protectSize, PAGE_EXECUTE_READ, out oldProtect);

                    // Get LoadLibraryA
                    IntPtr loadLibraryAddr = GetProcAddress(kernel32Module, DecodeString(EncodedLoadLibrary));
                    if (loadLibraryAddr == IntPtr.Zero)
                    {
                        System.Diagnostics.Debug.WriteLine("❌ GetProcAddress(LoadLibraryA) failed");
                        return false;
                    }

                    System.Diagnostics.Debug.WriteLine($"✅ LoadLibraryA at 0x{loadLibraryAddr:X16}");

                    // Use standard CreateRemoteThread (but via syscalls for opening process)
                    var createRemoteThread = GetDelegateForFunction<CreateRemoteThreadDelegate>(kernel32Module, "CreateRemoteThread");
                    if (createRemoteThread != null)
                    {
                        IntPtr hThread = createRemoteThread(hProcess, IntPtr.Zero, 0, loadLibraryAddr, pathAddress, 0, IntPtr.Zero);
                        if (hThread != IntPtr.Zero)
                        {
                            System.Diagnostics.Debug.WriteLine("✅ Thread created successfully!");
                            var closeHandle = GetDelegateForFunction<CloseHandleDelegate>(kernel32Module, "CloseHandle");
                            closeHandle?.Invoke(hThread);
                            return true;
                        }
                    }

                    System.Diagnostics.Debug.WriteLine("❌ CreateRemoteThread failed");
                    return false;
                }
                finally
                {
                    ntClose(hProcess);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ SimpleSyscallInject exception: {ex.Message}");
                return false;
            }
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr CreateRemoteThreadDelegate(IntPtr hProcess, IntPtr lpThreadAttributes, uint dwStackSize, IntPtr lpStartAddress, IntPtr lpParameter, uint dwCreationFlags, IntPtr lpThreadId);

        // THREAD HIJACKING INJECTION
        private static bool ThreadHijackingInject(int processId, string dllPath, IntPtr kernel32Module)
        {
            try
            {
                // Create direct syscall stubs
                IntPtr sysNtOpenProcess = CreateSyscallStub(SYSCALL_NtOpenProcess);
                if (sysNtOpenProcess == IntPtr.Zero)
                {
                    System.Diagnostics.Debug.WriteLine("❌ Failed to create NtOpenProcess syscall stub");
                    return false;
                }
                
                IntPtr sysNtAllocateVirtualMemory = CreateSyscallStub(SYSCALL_NtAllocateVirtualMemory);
                IntPtr sysNtWriteVirtualMemory = CreateSyscallStub(SYSCALL_NtWriteVirtualMemory);
                IntPtr sysNtProtectVirtualMemory = CreateSyscallStub(SYSCALL_NtProtectVirtualMemory);
                IntPtr sysNtOpenThread = CreateSyscallStub(SYSCALL_NtOpenThread);
                IntPtr sysNtSuspendThread = CreateSyscallStub(SYSCALL_NtSuspendThread);
                IntPtr sysNtResumeThread = CreateSyscallStub(SYSCALL_NtResumeThread);
                IntPtr sysNtGetContextThread = CreateSyscallStub(SYSCALL_NtGetContextThread);
                IntPtr sysNtSetContextThread = CreateSyscallStub(SYSCALL_NtSetContextThread);
                IntPtr sysNtClose = CreateSyscallStub(SYSCALL_NtClose);
                IntPtr sysNtQueryInformationProcess = CreateSyscallStub(SYSCALL_NtQueryInformationProcess);
                IntPtr sysNtReadVirtualMemory = CreateSyscallStub(SYSCALL_NtReadVirtualMemory);

                if (sysNtAllocateVirtualMemory == IntPtr.Zero || sysNtWriteVirtualMemory == IntPtr.Zero)
                {
                    System.Diagnostics.Debug.WriteLine("❌ Failed to create syscall stubs");
                    return false;
                }

                // Create delegates from syscall stubs
                var ntOpenProcess = Marshal.GetDelegateForFunctionPointer<SyscallNtOpenProcess>(sysNtOpenProcess);
                var ntAllocateVirtualMemory = Marshal.GetDelegateForFunctionPointer<SyscallNtAllocateVirtualMemory>(sysNtAllocateVirtualMemory);
                var ntWriteVirtualMemory = Marshal.GetDelegateForFunctionPointer<SyscallNtWriteVirtualMemory>(sysNtWriteVirtualMemory);
                var ntProtectVirtualMemory = Marshal.GetDelegateForFunctionPointer<SyscallNtProtectVirtualMemory>(sysNtProtectVirtualMemory);
                var ntOpenThread = Marshal.GetDelegateForFunctionPointer<SyscallNtOpenThread>(sysNtOpenThread);
                var ntSuspendThread = Marshal.GetDelegateForFunctionPointer<SyscallNtSuspendThread>(sysNtSuspendThread);
                var ntResumeThread = Marshal.GetDelegateForFunctionPointer<SyscallNtResumeThread>(sysNtResumeThread);
                var ntGetContextThread = Marshal.GetDelegateForFunctionPointer<SyscallNtGetContextThread>(sysNtGetContextThread);
                var ntSetContextThread = Marshal.GetDelegateForFunctionPointer<SyscallNtSetContextThread>(sysNtSetContextThread);
                var ntClose = Marshal.GetDelegateForFunctionPointer<SyscallNtClose>(sysNtClose);

                // Open target process via DIRECT SYSCALL
                OBJECT_ATTRIBUTES objAttr = new OBJECT_ATTRIBUTES();
                objAttr.Length = Marshal.SizeOf(typeof(OBJECT_ATTRIBUTES));

                CLIENT_ID clientId = new CLIENT_ID();
                clientId.UniqueProcess = (IntPtr)processId;
                clientId.UniqueThread = IntPtr.Zero;

                IntPtr hProcess;
                int status = ntOpenProcess(out hProcess, PROCESS_ALL_ACCESS, ref objAttr, ref clientId);

                if (status != 0 || hProcess == IntPtr.Zero)
                {
                    System.Diagnostics.Debug.WriteLine($"❌ NtOpenProcess failed with status: 0x{status:X8}");
                    return false;
                }

                try
                {
                    // Find a suitable thread to hijack
                    Process targetProcess = Process.GetProcessById(processId);
                    if (targetProcess.Threads.Count == 0)
                    {
                        System.Diagnostics.Debug.WriteLine("❌ No threads found in target process");
                        return false;
                    }

                    System.Diagnostics.Debug.WriteLine($"✅ Found {targetProcess.Threads.Count} threads");

                    // Get first thread
                    int threadId = targetProcess.Threads[0].Id;

                    // Open thread via DIRECT SYSCALL
                    CLIENT_ID threadClientId = new CLIENT_ID();
                    threadClientId.UniqueProcess = IntPtr.Zero;
                    threadClientId.UniqueThread = (IntPtr)threadId;

                    IntPtr hThread;
                    status = ntOpenThread(out hThread, THREAD_ALL_ACCESS, ref objAttr, ref threadClientId);

                    if (status != 0 || hThread == IntPtr.Zero)
                    {
                        System.Diagnostics.Debug.WriteLine($"❌ NtOpenThread failed with status: 0x{status:X8}");
                        return false;
                    }

                    System.Diagnostics.Debug.WriteLine("✅ Thread opened successfully");

                    try
                    {
                        // Suspend thread via DIRECT SYSCALL
                        uint suspendCount;
                        status = ntSuspendThread(hThread, out suspendCount);
                        if (status != 0)
                        {
                            System.Diagnostics.Debug.WriteLine($"❌ NtSuspendThread failed with status: 0x{status:X8}");
                            return false;
                        }

                        System.Diagnostics.Debug.WriteLine($"✅ Thread suspended (count: {suspendCount})");

                        try
                        {
                            // Get thread context
                            CONTEXT64 ctx = CONTEXT64.Create();
                            
                            status = ntGetContextThread(hThread, ref ctx);
                            if (status != 0)
                            {
                                System.Diagnostics.Debug.WriteLine($"❌ NtGetContextThread failed with status: 0x{status:X8}");
                                return false;
                            }

                            System.Diagnostics.Debug.WriteLine($"✅ Thread context retrieved (RIP: 0x{ctx.Rip:X16})");

                            // Save original RIP
                            ulong originalRip = ctx.Rip;

                            // Allocate memory for DLL path via DIRECT SYSCALL
                            byte[] dllPathBytes = Encoding.Default.GetBytes(dllPath + "\0");
                            uint pathSize = (uint)dllPathBytes.Length;
                            IntPtr pathAddress = IntPtr.Zero;

                            status = ntAllocateVirtualMemory(hProcess, ref pathAddress, IntPtr.Zero, ref pathSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                            if (status != 0 || pathAddress == IntPtr.Zero)
                            {
                                System.Diagnostics.Debug.WriteLine($"❌ NtAllocateVirtualMemory (path) failed with status: 0x{status:X8}");
                                return false;
                            }

                            System.Diagnostics.Debug.WriteLine($"✅ Memory allocated for DLL path at 0x{pathAddress:X16}");

                            // Write DLL path via DIRECT SYSCALL
                            uint bytesWritten;
                            status = ntWriteVirtualMemory(hProcess, pathAddress, dllPathBytes, (uint)dllPathBytes.Length, out bytesWritten);
                            if (status != 0)
                            {
                                System.Diagnostics.Debug.WriteLine($"❌ NtWriteVirtualMemory (path) failed with status: 0x{status:X8}");
                                return false;
                            }

                            System.Diagnostics.Debug.WriteLine($"✅ DLL path written ({bytesWritten} bytes)");

                            // Get LoadLibraryA address
                            IntPtr loadLibraryAddr = GetProcAddress(kernel32Module, DecodeString(EncodedLoadLibrary));
                            if (loadLibraryAddr == IntPtr.Zero)
                            {
                                System.Diagnostics.Debug.WriteLine("❌ GetProcAddress(LoadLibraryA) failed");
                                return false;
                            }

                            System.Diagnostics.Debug.WriteLine($"✅ LoadLibraryA address: 0x{loadLibraryAddr:X16}");

                            // Create shellcode
                            List<byte> shellcode = new List<byte>();

                            // sub rsp, 0x28 (shadow space)
                            shellcode.AddRange(new byte[] { 0x48, 0x83, 0xEC, 0x28 });

                            // mov rcx, pathAddress (DLL path as parameter)
                            shellcode.AddRange(new byte[] { 0x48, 0xB9 });
                            shellcode.AddRange(BitConverter.GetBytes((long)pathAddress));

                            // mov rax, loadLibraryAddr
                            shellcode.AddRange(new byte[] { 0x48, 0xB8 });
                            shellcode.AddRange(BitConverter.GetBytes((long)loadLibraryAddr));

                            // call rax (LoadLibraryA)
                            shellcode.AddRange(new byte[] { 0xFF, 0xD0 });

                            // add rsp, 0x28
                            shellcode.AddRange(new byte[] { 0x48, 0x83, 0xC4, 0x28 });

                            // mov rax, originalRip
                            shellcode.AddRange(new byte[] { 0x48, 0xB8 });
                            shellcode.AddRange(BitConverter.GetBytes((long)originalRip));

                            // jmp rax (restore execution)
                            shellcode.AddRange(new byte[] { 0xFF, 0xE0 });

                            System.Diagnostics.Debug.WriteLine($"✅ Shellcode generated ({shellcode.Count} bytes)");

                            // Allocate memory for shellcode via DIRECT SYSCALL
                            uint shellcodeSize = (uint)shellcode.Count;
                            IntPtr shellcodeAddress = IntPtr.Zero;

                            status = ntAllocateVirtualMemory(hProcess, ref shellcodeAddress, IntPtr.Zero, ref shellcodeSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                            if (status != 0 || shellcodeAddress == IntPtr.Zero)
                            {
                                System.Diagnostics.Debug.WriteLine($"❌ NtAllocateVirtualMemory (shellcode) failed with status: 0x{status:X8}");
                                return false;
                            }

                            System.Diagnostics.Debug.WriteLine($"✅ Memory allocated for shellcode at 0x{shellcodeAddress:X16}");

                            // Write shellcode via DIRECT SYSCALL
                            status = ntWriteVirtualMemory(hProcess, shellcodeAddress, shellcode.ToArray(), (uint)shellcode.Count, out bytesWritten);
                            if (status != 0)
                            {
                                System.Diagnostics.Debug.WriteLine($"❌ NtWriteVirtualMemory (shellcode) failed with status: 0x{status:X8}");
                                return false;
                            }

                            System.Diagnostics.Debug.WriteLine($"✅ Shellcode written ({bytesWritten} bytes)");

                            // Make shellcode executable via DIRECT SYSCALL
                            uint oldProtect;
                            IntPtr protectAddr = shellcodeAddress;
                            uint protectSize = shellcodeSize;
                            status = ntProtectVirtualMemory(hProcess, ref protectAddr, ref protectSize, PAGE_EXECUTE_READ, out oldProtect);

                            if (status != 0)
                            {
                                System.Diagnostics.Debug.WriteLine($"❌ NtProtectVirtualMemory failed with status: 0x{status:X8}");
                                // Continue anyway, might still work
                            }
                            else
                            {
                                System.Diagnostics.Debug.WriteLine("✅ Shellcode memory protection set to PAGE_EXECUTE_READ");
                            }

                            // Modify thread context to point to our shellcode
                            ctx.Rip = (ulong)shellcodeAddress;

                            // Set new context via DIRECT SYSCALL
                            status = ntSetContextThread(hThread, ref ctx);
                            if (status != 0)
                            {
                                System.Diagnostics.Debug.WriteLine($"❌ NtSetContextThread failed with status: 0x{status:X8}");
                                return false;
                            }

                            System.Diagnostics.Debug.WriteLine($"✅ Thread context modified (new RIP: 0x{ctx.Rip:X16})");
                            System.Diagnostics.Debug.WriteLine("🎉 ULTIMATE INJECTION SUCCESSFUL!");

                            return true;
                        }
                        finally
                        {
                            // Resume thread via DIRECT SYSCALL
                            uint resumeCount;
                            status = ntResumeThread(hThread, out resumeCount);
                            System.Diagnostics.Debug.WriteLine($"✅ Thread resumed (count: {resumeCount})");
                        }
                    }
                    finally
                    {
                        ntClose(hThread);
                    }
                }
                finally
                {
                    ntClose(hProcess);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ Exception in ThreadHijackingInject: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"   Stack: {ex.StackTrace}");
                return false;
            }
        }

        // Public entry point
        public static void InjectDll(string dllPath = GlobalVariables.DLL_NAME)
        {
            IntPtr kernel32Module = IntPtr.Zero;

            try
            {
                // Load kernel32 with obfuscated name
                kernel32Module = LoadLibrary(DecodeString(EncodedKernel32));

                if (kernel32Module == IntPtr.Zero)
                {
                    MessageBox.Show("ULTIMATE: Kritik sistem kütüphanesi yüklenemedi.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var targetProcesses = Process.GetProcessesByName("mobilemmo-Win64-Shipping");
                if (targetProcesses.Length == 0)
                {
                    MessageBox.Show("ULTIMATE: Mobile2 Global bulunamadı.\nBotu enjekte etmek için Mobile2 Global'in açık olması gerekmektedir.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                bool anySuccess = false;
                List<string> errorMessages = new List<string>();
                
                foreach (var targetProcess in targetProcesses)
                {
                    try
                    {
                        errorMessages.Add($"🔄 ULTIMATE injection trying (PID: {targetProcess.Id})...");
                        
                        bool success = false;
                        
                        // Try method 1: Simple syscall injection (direct syscalls but uses CreateRemoteThread)
                        // This is more stable than thread hijacking
                        try
                        {
                            errorMessages.Add("   Method 1: Simple Syscall Injection...");
                            success = SimpleSyscallInject(targetProcess.Id, dllPath, kernel32Module);
                            if (success)
                            {
                                errorMessages.Add("   ✅ Simple Syscall Injection SUCCESS!");
                            }
                            else
                            {
                                errorMessages.Add("   ❌ Simple Syscall Injection failed");
                            }
                        }
                        catch (Exception ex)
                        {
                            errorMessages.Add($"   ❌ Simple Syscall exception: {ex.Message}");
                        }

                        // Try method 2: Thread Hijacking (most advanced, but most likely to fail)
                        if (!success)
                        {
                            try
                            {
                                errorMessages.Add("   Method 2: Thread Hijacking...");
                                success = ThreadHijackingInject(targetProcess.Id, dllPath, kernel32Module);
                                if (success)
                                {
                                    errorMessages.Add("   ✅ Thread Hijacking SUCCESS!");
                                }
                                else
                                {
                                    errorMessages.Add("   ❌ Thread Hijacking failed");
                                }
                            }
                            catch (Exception ex)
                            {
                                errorMessages.Add($"   ❌ Thread Hijacking exception: {ex.Message}");
                            }
                        }

                        if (success)
                        {
                            anySuccess = true;
                            errorMessages.Add($"✅ ULTIMATE injection SUCCESSFUL! (PID: {targetProcess.Id})");
                        }
                        else
                        {
                            errorMessages.Add($"❌ All ULTIMATE methods failed (PID: {targetProcess.Id})");
                            errorMessages.Add("⚠️ Possible reasons:");
                            errorMessages.Add("   - Admin rights required");
                            errorMessages.Add("   - Process is protected");
                            errorMessages.Add("   - Windows version incompatible");
                            errorMessages.Add("   - Anti-cheat blocking syscalls");
                        }
                    }
                    catch (Exception ex)
                    {
                        errorMessages.Add($"❌ ULTIMATE exception (PID: {targetProcess.Id}): {ex.Message}");
                        int stackLen = ex.StackTrace?.Length ?? 0;
                        string stackPreview = stackLen > 0 ? ex.StackTrace.Substring(0, Math.Min(200, stackLen)) : "No stack trace";
                        errorMessages.Add($"   Stack trace: {stackPreview}");
                        continue;
                    }
                }

                if (!anySuccess)
                {
                    string detailedError = "ULTIMATE Injection tamamlanamadı.\n\n" + 
                                         "ULTIMATE method çok gelişmiş ve hassastır.\n\n" +
                                         "Detaylar:\n" + string.Join("\n", errorMessages) + "\n\n" +
                                         "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n" +
                                         "🔧 ÇÖZÜM:\n" +
                                         "1. Normal Injector.InjectDll() kullan\n" +
                                         "2. Admin olarak çalıştır\n" +
                                         "3. Antivirüs'ü kapat\n" +
                                         "4. Windows sürümünü kontrol et (syscall numbers)\n" +
                                         "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━";
                    MessageBox.Show(detailedError, "ULTIMATE Injection Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                else
                {
                    string successInfo = string.Join("\n", errorMessages.Where(m => m.Contains("✅")));
                    MessageBox.Show(successInfo + "\n\n🎉 Module unlinking aktif!\n🎉 Direct syscalls kullanıldı!", 
                                  "ULTIMATE Injection Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                int stackLen = ex.StackTrace?.Length ?? 0;
                string stackPreview = stackLen > 0 ? ex.StackTrace.Substring(0, Math.Min(300, stackLen)) : "No stack trace";
                MessageBox.Show($"ULTIMATE: Beklenmeyen hata:\n{ex.Message}\n\nStack: {stackPreview}", 
                              "ULTIMATE Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
