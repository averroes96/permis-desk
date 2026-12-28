using System.Reflection.PortableExecutable;
using Xunit;

namespace AutoEcole.Documents.Tests;

/// <summary>
/// Windows refuses to load a library that needs even one function it does not have. From version 2026.6.1 on, QuestPDF's
/// 32-bit file needs one that came with Windows 8: on a 32-bit Windows 7 the program starts, but no PDF can be made
/// (docs/adr/005). These tests read what the shipped files need without running them, so they work on any computer.
/// </summary>
public class Windows7LibraryTests
{
    /// <summary>
    /// The Windows functions QuestPDF's files have needed so far, by library. All of them exist in Windows 7 SP1. Before
    /// adding one, read "Minimum supported client" on Microsoft's page about it: it must be Windows 7 or older.
    /// </summary>
    private const string InWindows7 = @"
        advapi32.dll CryptAcquireContextW CryptGenRandom CryptReleaseContext
        fontsub.dll CreateFontPackage
        kernel32.dll AcquireSRWLockExclusive CloseHandle CompareStringW CreateEventA CreateEventW CreateFileA CreateFileMappingA
            CreateFileW CreateSemaphoreA DecodePointer DeleteCriticalSection DuplicateHandle EncodePointer EnterCriticalSection
            EnumSystemLocalesW ExitProcess FileTimeToSystemTime FindClose FindFirstFileExW FindFirstFileW FindNextFileW FlsAlloc
            FlsFree FlsGetValue FlsSetValue FlushFileBuffers FormatMessageA FreeEnvironmentStringsW FreeLibrary GetACP GetCPInfo
            GetCommandLineA GetCommandLineW GetConsoleMode GetConsoleOutputCP GetCurrentDirectoryW GetCurrentProcess
            GetCurrentProcessId GetCurrentThread GetCurrentThreadId GetDriveTypeW GetEnvironmentStringsW GetEnvironmentVariableA
            GetFileInformationByHandle GetFileSize GetFileSizeEx GetFileType GetFullPathNameW GetLastError GetLocalTime
            GetLocaleInfoW GetModuleFileNameW GetModuleHandleA GetModuleHandleExW GetModuleHandleW GetOEMCP GetProcAddress
            GetProcessAffinityMask GetProcessHeap GetStartupInfoW GetStdHandle GetStringTypeW GetSystemTime GetSystemTimeAsFileTime
            GetThreadContext GetThreadPriority GetTickCount GetTimeZoneInformation GetUserDefaultLCID HeapAlloc HeapFree HeapReAlloc
            HeapSize InitOnceExecuteOnce InitializeCriticalSection InitializeCriticalSectionAndSpinCount InitializeCriticalSectionEx
            InitializeSListHead InterlockedFlushSList IsDebuggerPresent IsProcessorFeaturePresent IsValidCodePage IsValidLocale
            LCMapStringEx LCMapStringW LeaveCriticalSection LoadLibraryA LoadLibraryExW LoadLibraryW LocalFree MapViewOfFile
            MultiByteToWideChar OpenProcess OutputDebugStringA PeekNamedPipe QueryPerformanceCounter QueryPerformanceFrequency
            RaiseException ReadConsoleW ReadFile ReleaseSRWLockExclusive ReleaseSemaphore ResetEvent ResumeThread RtlCaptureContext
            RtlLookupFunctionEntry RtlPcToFileHeader RtlUnwind RtlUnwindEx RtlVirtualUnwind SetEndOfFile SetEnvironmentVariableW
            SetEvent SetFilePointerEx SetLastError SetProcessAffinityMask SetStdHandle SetThreadContext SetThreadPriority
            SetUnhandledExceptionFilter Sleep SleepConditionVariableSRW SuspendThread SystemTimeToFileTime
            SystemTimeToTzSpecificLocalTime TerminateProcess TlsAlloc TlsFree TlsGetValue TlsSetValue TryAcquireSRWLockExclusive
            TryEnterCriticalSection UnhandledExceptionFilter UnmapViewOfFile VirtualProtect VirtualQuery WaitForMultipleObjects
            WaitForSingleObject WakeAllConditionVariable WideCharToMultiByte WriteConsoleW WriteFile
        ole32.dll CoCreateGuid CoCreateInstance
        user32.dll SystemParametersInfoW";

    [Theory]
    [InlineData("win-x86")]
    [InlineData("win-x64")]
    public void The_PDF_library_needs_no_function_that_Windows_7_lacks(string platform)
    {
        var known = new HashSet<string>();
        var library = "";
        foreach (var word in InWindows7.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (word.EndsWith(".dll", StringComparison.Ordinal))
            {
                library = word;
            }
            else
            {
                known.Add(library + " " + word);
            }
        }

        var files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "runtimes", platform, "native"), "*.dll");
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var needs = Needs(file);
            Assert.NotEmpty(needs);
            var unknown = needs.Where(need => !known.Contains(need) && !IsCRuntime(Path.GetFileName(file), need)).ToList();
            Assert.True(unknown.Count == 0,
                Path.GetFileName(file) + " (" + platform + ") needs functions that may be missing from Windows 7: " + string.Join(", ", unknown)
                + ". If one is, no PDF can be made there: stay on the previous QuestPDF version (docs/adr/005).");
        }
    }

    [Fact]
    public void The_program_never_loads_the_library_that_needs_more_than_Windows_7_has()
    {
        // The 64-bit qpdf.dll needs the api-ms-win-crt files. A Windows 7 that stayed offline may not have them, and the setup
        // does not bring them. QuestPDF loads that library for DocumentOperation only, which merges or changes finished PDFs.
        var source = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src"));
        var files = Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories);

        Assert.NotEmpty(files);
        Assert.DoesNotContain(files, file => File.ReadAllText(file).Contains("DocumentOperation", StringComparison.Ordinal));
    }

    /// <summary>msvcrt.dll is part of Windows 7. The api-ms-win-crt files are not: only the library never loaded may need them.</summary>
    private static bool IsCRuntime(string file, string need)
    {
        return need.StartsWith("msvcrt.dll ", StringComparison.Ordinal) ||
               (file == "qpdf.dll" && need.StartsWith("api-ms-win-crt-", StringComparison.Ordinal));
    }

    /// <summary>The import table of a Windows library: "kernel32.dll CreateFileW", or "library #12" for a function known by number.</summary>
    private static List<string> Needs(string path)
    {
        using var file = new PEReader(File.OpenRead(path));
        var header = file.PEHeaders.PEHeader!;
        var needs = new List<string>();
        var libraries = file.GetSectionData(header.ImportTableDirectory.RelativeVirtualAddress).GetReader();
        while (true)
        {
            var names = libraries.ReadInt32();
            libraries.ReadInt64();
            var libraryName = libraries.ReadInt32();
            var addresses = libraries.ReadInt32();
            if (libraryName == 0)
            {
                return needs;
            }

            var library = TextAt(file, libraryName).ToLowerInvariant();
            var functions = file.GetSectionData(names != 0 ? names : addresses).GetReader();
            while (true)
            {
                var function = header.Magic == PEMagic.PE32Plus ? functions.ReadInt64() : functions.ReadInt32();
                if (function == 0)
                {
                    break;
                }

                // The highest bit marks a number; otherwise it is where the name is, after a two-byte hint.
                needs.Add(library + " " + (function < 0 ? "#" + (function & 0xFFFF) : TextAt(file, (int)function + 2)));
            }
        }
    }

    private static string TextAt(PEReader file, int address)
    {
        var text = file.GetSectionData(address).GetReader();
        return text.ReadUTF8(text.IndexOf(0));
    }
}
