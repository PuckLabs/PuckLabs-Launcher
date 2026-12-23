// PuckLabs's read-only hardware probe. Output is UTF-8, one record per line.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <dxgi.h>
#include <intrin.h>
#include <cstdio>
#include <cstring>
#include <cwchar>

#ifdef PUCKLABS_WITH_ADLX
#include <ADLX.h>
#include <I3DSettings1.h>

namespace {
using namespace adlx;

// Protocol used by Card.Probe: -1 unknown, 0 unsupported, 1 disabled, 2 enabled.
int readAfmf(IADLXSystem* system) {
    IADLX3DSettingsServicesPtr settings;
    if (!ADLX_SUCCEEDED(system->Get3DSettingsServices(&settings)) || !settings)
        return -1;
    IADLX3DSettingsServices1Ptr extended(settings);
    if (!extended) return -1;
    IADLX3DAMDFluidMotionFramesPtr option;
    if (!ADLX_SUCCEEDED(extended->GetAMDFluidMotionFrames(&option)) || !option)
        return -1;
    adlx_bool value = false;
    if (!ADLX_SUCCEEDED(option->IsSupported(&value))) return -1;
    if (!value) return 0;
    if (!ADLX_SUCCEEDED(option->IsEnabled(&value))) return -1;
    return value ? 2 : 1;
}

int afmf() {
    HMODULE library = LoadLibraryExW(L"amdadlx64.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (!library) return -1;
    auto queryVersion = reinterpret_cast<ADLXQueryFullVersion_Fn>(
        GetProcAddress(library, "ADLXQueryFullVersion"));
    auto initialize = reinterpret_cast<ADLXInitialize_Fn>(GetProcAddress(library, "ADLXInitialize"));
    auto terminate = reinterpret_cast<ADLXTerminate_Fn>(GetProcAddress(library, "ADLXTerminate"));
    adlx_uint64 version = 0;
    IADLXSystem* system = nullptr;
    int result = -1;
    if (queryVersion && initialize && terminate && ADLX_SUCCEEDED(queryVersion(&version)) &&
        version >= ADLX_MAKE_FULL_VER(1, 3, 0, 0) && ADLX_SUCCEEDED(initialize(version, &system))) {
        if (system) result = readAfmf(system);
        terminate();
    }
    FreeLibrary(library);
    return result;
}
} // namespace
#else
static int afmf() { return -1; }
#endif

static bool avx2Available() {
    int regs[4] = {};
    __cpuid(regs, 0);
    if (regs[0] < 7) return false;
    __cpuid(regs, 1);
    // Both AVX and OSXSAVE must be available before reading XCR0.
    constexpr int required = (1 << 27) | (1 << 28);
    if ((regs[2] & required) != required || (_xgetbv(0) & 6) != 6) return false;
    __cpuidex(regs, 7, 0);
    return (regs[1] & (1 << 5)) != 0;
}

static const char* field(char* name) {
    for (char* p = name; *p; ++p)
        if (*p == '|' || *p == '\r' || *p == '\n') *p = ' ';
    return name;
}

int wmain(int argc, wchar_t** argv) {
    if (argc == 2 && std::wcscmp(argv[1], L"--afmf") == 0) {
        std::printf("%d\n", afmf());
        return 0;
    }
    if (argc != 1) return 2;

    char cpu[49] = "x64";
    int regs[4] = {};
    __cpuid(regs, static_cast<int>(0x80000000u));
    if (static_cast<unsigned>(regs[0]) >= 0x80000004u) {
        for (int i = 0; i < 3; ++i) {
            __cpuid(regs, static_cast<int>(0x80000002u + i));
            std::memcpy(cpu + i * 16, regs, 16);
        }
    }
    MEMORYSTATUSEX memory = {};
    memory.dwLength = sizeof(memory);
    if (!GlobalMemoryStatusEx(&memory)) return 1;
    DEVMODEW mode = {};
    mode.dmSize = sizeof(mode);
    EnumDisplaySettingsW(nullptr, ENUM_CURRENT_SETTINGS, &mode);
    std::printf("SYS|%s|%llu|%lu|%lu|%lu|%d|%llu\n", field(cpu), memory.ullTotalPhys >> 20,
                mode.dmPelsWidth, mode.dmPelsHeight, mode.dmDisplayFrequency,
                static_cast<int>(avx2Available()), memory.ullAvailPageFile >> 20);

    IDXGIFactory1* factory = nullptr;
    if (FAILED(CreateDXGIFactory1(IID_PPV_ARGS(&factory)))) return 1;
    IDXGIAdapter1* adapter = nullptr;
    for (UINT n = 0; factory->EnumAdapters1(n, &adapter) == S_OK; ++n) {
        DXGI_ADAPTER_DESC1 desc = {};
        if (SUCCEEDED(adapter->GetDesc1(&desc)) && !(desc.Flags & DXGI_ADAPTER_FLAG_SOFTWARE)) {
            char name[640] = {};
            if (WideCharToMultiByte(CP_UTF8, 0, desc.Description, -1, name,
                                    sizeof(name), nullptr, nullptr) > 0) {
                std::printf("GPU|%s|%04x|%llu|%04x\n", field(name), desc.VendorId,
                            static_cast<unsigned long long>(desc.DedicatedVideoMemory) >> 20,
                            desc.DeviceId);
            }
        }
        adapter->Release();
    }
    factory->Release();
    return 0;
}
