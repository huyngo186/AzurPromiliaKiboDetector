#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <array>
#include <filesystem>
#include <string>
#if defined(APMI_XINPUT_API) && APMI_XINPUT_API == 13
#include "build/xinput1_3_forwarders.h"
#else
#include "build/xinput1_4_forwarders.h"
#endif

#ifndef APMI_CONFIG_FILE
#define APMI_CONFIG_FILE L"E:\\APMI_Local\\apmi-xinput.ini"
#endif

namespace {
std::wstring executable_path() {
    std::array<wchar_t, 32768> value{};
    DWORD size = GetModuleFileNameW(nullptr, value.data(), static_cast<DWORD>(value.size()));
    return size && size < value.size() ? std::wstring(value.data(), size) : L"";
}

std::wstring setting(const std::wstring& ini, const wchar_t* key, const wchar_t* fallback = L"") {
    std::array<wchar_t, 32768> value{};
    GetPrivateProfileStringW(L"Loader", key, fallback, value.data(),
        static_cast<DWORD>(value.size()), ini.c_str());
    return value.data();
}

std::string utf8(const std::wstring& value) {
    int size = WideCharToMultiByte(CP_UTF8, 0, value.c_str(), -1, nullptr, 0, nullptr, nullptr);
    if (size <= 1) return {};
    std::string result(size, '\0');
    WideCharToMultiByte(CP_UTF8, 0, value.c_str(), -1, result.data(), size, nullptr, nullptr);
    result.pop_back();
    return result;
}

void append(const std::filesystem::path& path, const std::string& text) {
    HANDLE file = CreateFileW(path.c_str(), FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE,
        nullptr, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (file == INVALID_HANDLE_VALUE) return;
    SYSTEMTIME time{}; GetLocalTime(&time);
    char prefix[80]{};
    wsprintfA(prefix, "%04u-%02u-%02u %02u:%02u:%02u PID=%lu ",
        time.wYear, time.wMonth, time.wDay, time.wHour, time.wMinute, time.wSecond, GetCurrentProcessId());
    std::string line = std::string(prefix) + text + "\r\n";
    DWORD written = 0;
    WriteFile(file, line.data(), static_cast<DWORD>(line.size()), &written, nullptr);
    FlushFileBuffers(file);
    CloseHandle(file);
}

DWORD WINAPI bootstrap(void*) noexcept {
    // Work starts after DllMain releases the Windows loader lock.
    try {
        HMODULE pinned = nullptr;
        GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_PIN,
            reinterpret_cast<LPCWSTR>(&bootstrap), &pinned);
        std::array<wchar_t, 32768> override_ini{};
        DWORD count = GetEnvironmentVariableW(L"APMI_XINPUT_CONFIG", override_ini.data(),
            static_cast<DWORD>(override_ini.size()));
        std::wstring ini;
        if (count && count < override_ini.size()) ini = override_ini.data();
        else {
            std::array<wchar_t, 32768> proxy_path{};
            DWORD size = GetModuleFileNameW(pinned, proxy_path.data(), static_cast<DWORD>(proxy_path.size()));
            const auto local_ini = size && size < proxy_path.size()
                ? std::filesystem::path(proxy_path.data()).parent_path() / L"azurlua-bootstrap.ini" : std::filesystem::path();
            ini = !local_ini.empty() && std::filesystem::is_regular_file(local_ini) ? local_ini.wstring() : APMI_CONFIG_FILE;
        }
        const std::filesystem::path log_folder(setting(ini, L"LogDirectory"));
        if (!log_folder.is_absolute()) return 1;
        std::error_code error;
        std::filesystem::create_directories(log_folder, error);
        const auto log = log_folder / (L"apmi-xinput-" + std::to_wstring(GetCurrentProcessId()) + L".log");
        append(log, "PROXY_ENTERED executable=" + utf8(executable_path()));
        if (GetPrivateProfileIntW(L"Loader", L"Enabled", 0, ini.c_str()) != 1) {
            append(log, "DISABLED by configuration"); return 0;
        }
        const std::filesystem::path game(setting(ini, L"Game"));
        const std::filesystem::path library(setting(ini, L"Library"));
        if (!game.is_absolute() || !library.is_absolute()) {
            append(log, "CONFIG_ERROR Game and Library must be absolute paths"); return 2;
        }
        // Restrict this loader to the exact configured executable, not all Unity games.
        if (!std::filesystem::equivalent(game, executable_path(), error) || error) {
            append(log, "TARGET_MISMATCH payload not loaded"); return 3;
        }
        if (!std::filesystem::is_regular_file(library)) {
            append(log, "PAYLOAD_MISSING " + utf8(library.wstring())); return 4;
        }
        UINT delay = GetPrivateProfileIntW(L"Loader", L"DelayMs", 0, ini.c_str());
        if (delay > 30000) { append(log, "CONFIG_ERROR DelayMs exceeds 30000"); return 5; }
        if (delay) Sleep(delay);
        append(log, "APMI_LOAD_BEGIN " + utf8(library.wstring()));
        SetLastError(0);
        HMODULE loaded = LoadLibraryExW(library.c_str(), nullptr,
            LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
        DWORD load_error = GetLastError();
        if (!loaded) {
            append(log, "APMI_LOAD_FAILED win32=" + std::to_string(load_error)); return 6;
        }
        std::array<wchar_t, 32768> actual{};
        GetModuleFileNameW(loaded, actual.data(), static_cast<DWORD>(actual.size()));
        error.clear();
        if (!std::filesystem::equivalent(library, actual.data(), error) || error) {
            append(log, "APMI_PATH_MISMATCH actual=" + utf8(actual.data())); return 7;
        }
        append(log, "APMI_DLL_LOADED actual=" + utf8(actual.data()));
        append(log, "Graphics initialization and visible mod effect still require in-game verification.");
        return 0;
    } catch (...) { return 8; }
}
}

BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(instance);
        HANDLE thread = CreateThread(nullptr, 0, bootstrap, nullptr, 0, nullptr);
        if (thread) CloseHandle(thread);
    }
    return TRUE;
}
