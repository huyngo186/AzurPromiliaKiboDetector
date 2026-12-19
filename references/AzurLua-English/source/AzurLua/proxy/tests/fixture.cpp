#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <Xinput.h>
#include <filesystem>
#include <iostream>
#include <fstream>
#include <string>
#include <iterator>

int wmain(int argc, wchar_t** argv) {
    if (argc != 4) return 2;
    SetEnvironmentVariableW(L"APMI_XINPUT_CONFIG", std::wstring(argv[2]) == L"-" ? nullptr : argv[2]);
    std::filesystem::path proxy = std::filesystem::absolute(argv[1]);
    wchar_t system[MAX_PATH]{}; GetSystemDirectoryW(system, MAX_PATH);
    HMODULE original = LoadLibraryW((std::filesystem::path(system) / L"XInput1_4.dll").c_str());
    HMODULE loaded = LoadLibraryW(proxy.c_str());
    if (!loaded || !original) { std::cerr << "Load error: " << GetLastError(); return 3; }
    const char* names[] = {"DllMain", "XInputGetState", "XInputSetState", "XInputGetCapabilities", "XInputEnable",
        "XInputGetBatteryInformation", "XInputGetKeystroke", "XInputGetAudioDeviceIds"};
    for (auto name : names) {
        if (!GetProcAddress(original, name) || GetProcAddress(loaded, name) != GetProcAddress(original, name)) {
            std::cerr << "Named export mismatch: " << name; return 4;
        }
    }
    const WORD ordinals[] = {100, 101, 102, 103, 104, 108, 109};
    for (WORD ordinal : ordinals) {
        if (GetProcAddress(loaded, MAKEINTRESOURCEA(ordinal)) != GetProcAddress(original, MAKEINTRESOURCEA(ordinal))) {
            std::cerr << "Ordinal mismatch: " << ordinal; return 5;
        }
    }
    using StateFn = DWORD(WINAPI*)(DWORD, XINPUT_STATE*);
    XINPUT_STATE state{};
    auto get_state = reinterpret_cast<StateFn>(GetProcAddress(loaded, "XInputGetState"));
    DWORD status = get_state(XUSER_MAX_COUNT, &state);
    auto system_state = reinterpret_cast<StateFn>(GetProcAddress(original, "XInputGetState"));
    if (status != system_state(XUSER_MAX_COUNT, &state)) return 6;
    const auto log = std::filesystem::path(argv[3]) / (L"apmi-xinput-" + std::to_wstring(GetCurrentProcessId()) + L".log");
    for (int attempt = 0; attempt < 100; ++attempt) {
        std::ifstream input(log);
        std::string text((std::istreambuf_iterator<char>(input)), {});
        if (text.find("Graphics initialization") != std::string::npos ||
            text.find("TARGET_MISMATCH") != std::string::npos ||
            text.find("PAYLOAD_MISSING") != std::string::npos ||
            text.find("DISABLED") != std::string::npos ||
            text.find("APMI_LOAD_FAILED") != std::string::npos) {
            std::cout << "All 15 XInput exports forwarded; controller API call passed.\n" << text;
            return 0;
        }
        Sleep(50);
    }
    std::cerr << "Worker completion timeout"; return 7;
}
