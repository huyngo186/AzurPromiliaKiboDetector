#pragma once
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <filesystem>
#include <fstream>
#include <sstream>
#include <string>
#include <vector>
#include <map>
#include <set>
#include <algorithm>
#include <stdexcept>
#include <mutex>

namespace azml {
namespace fs = std::filesystem;
inline std::string utf8(std::wstring_view value) {
    if (value.empty()) return {};
    int count = WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, value.data(), static_cast<int>(value.size()), nullptr, 0, nullptr, nullptr);
    if (!count) throw std::runtime_error("Invalid Unicode text");
    std::string out(count, '\0');
    WideCharToMultiByte(CP_UTF8, 0, value.data(), static_cast<int>(value.size()), out.data(), count, nullptr, nullptr); return out;
}
inline fs::path path(std::string_view text) { return fs::path(std::u8string_view(reinterpret_cast<const char8_t*>(text.data()), text.size())); }
inline fs::path module_path(HMODULE module = nullptr) {
    std::wstring text(32768, '\0'); DWORD n = GetModuleFileNameW(module, text.data(), static_cast<DWORD>(text.size()));
    if (!n || n >= text.size()) throw std::runtime_error("GetModuleFileName failed"); text.resize(n); return text;
}
inline std::string read(const fs::path& file, size_t limit = 768 * 1024) {
    if (fs::file_size(file) > limit) throw std::runtime_error("File too large: " + utf8(file.wstring()));
    std::ifstream input(file, std::ios::binary); if (!input) throw std::runtime_error("Cannot read: " + utf8(file.wstring()));
    std::string text((std::istreambuf_iterator<char>(input)), {});
    if (text.starts_with("\xef\xbb\xbf")) text.erase(0, 3);
    if (text.find('\0') != text.npos) throw std::runtime_error("NUL in text file"); return text;
}
inline std::string trim(std::string value) {
    const auto a = value.find_first_not_of(" \t\r\n"), b = value.find_last_not_of(" \t\r\n");
    return a == value.npos ? "" : value.substr(a, b - a + 1);
}
inline bool valid_id(const std::string& id) {
    return !id.empty() && ((id[0]>='a'&&id[0]<='z')||(id[0]>='0'&&id[0]<='9')) && id.size() <= 96 && id != "." && id != ".." &&
        id.find_first_not_of("abcdefghijklmnopqrstuvwxyz0123456789._-") == id.npos;
}
inline fs::path child(const fs::path& root, const std::string& relative) {
    auto relative_path = path(relative);
    if (relative.empty() || relative_path.is_absolute() || relative.find(':') != relative.npos) throw std::runtime_error("Invalid relative path");
    auto base = fs::weakly_canonical(root), dest = fs::weakly_canonical(root / relative_path);
    auto b = base.begin(), d = dest.begin();
    for (; b != base.end(); ++b, ++d) if (d == dest.end() || _wcsicmp(b->c_str(), d->c_str())) throw std::runtime_error("Path escapes mod directory");
    if (d == dest.end()) throw std::runtime_error("Expected a file inside mod directory"); return dest;
}
inline void atomic_write(const fs::path& file, const std::string& text) {
    fs::create_directories(file.parent_path()); auto temp = file; temp += L".tmp";
    { std::ofstream out(temp, std::ios::binary | std::ios::trunc); out.write(text.data(), text.size()); if (!out) throw std::runtime_error("Write failed"); }
    DWORD error=ERROR_SUCCESS;
    for(int attempt=0;attempt<3;++attempt){
        if(MoveFileExW(temp.c_str(),file.c_str(),MOVEFILE_REPLACE_EXISTING|MOVEFILE_WRITE_THROUGH))return;
        error=GetLastError();
        if(error!=ERROR_SHARING_VIOLATION&&error!=ERROR_LOCK_VIOLATION&&error!=ERROR_ACCESS_DENIED)break;
        if(attempt<2)Sleep(1);
    }
    DeleteFileW(temp.c_str());
    throw std::runtime_error("Atomic rename failed win32="+std::to_string(error));
}
inline std::string json(const std::string& text) {
    std::string out = "\""; const char* digits = "0123456789abcdef";
    for (unsigned char ch : text) {
        if (ch == '"' || ch == '\\') { out += '\\'; out += ch; }
        else if (ch < 32) { out += "\\u00"; out += digits[ch >> 4]; out += digits[ch & 15]; }
        else out += ch;
    } return out + '"';
}
struct Manifest {
    std::string id, name, version, entry, description; std::vector<std::string> depends; fs::path directory; bool enabled = false;
};
inline Manifest manifest(const fs::path& directory) {
    auto text = read(directory / L"mod.ini", 16384); std::istringstream input(text); std::string line, section;
    std::map<std::string, std::string> values;
    const std::set<std::string> allowed{"api", "id", "name", "version", "entry", "description", "depends", "enabled"};
    while (std::getline(input, line)) {
        line = trim(line); if (line.empty() || line[0] == ';' || line[0] == '#') continue;
        if (line[0] == '[') { section = line; if (section != "[mod]") throw std::runtime_error("Unknown manifest section"); continue; }
        auto at = line.find('='); if (section != "[mod]" || at == line.npos) throw std::runtime_error("Invalid manifest line");
        auto key = trim(line.substr(0, at));
        if (!allowed.contains(key) || values.contains(key)) throw std::runtime_error("Unknown or duplicate manifest field: " + key);
        values[key] = trim(line.substr(at + 1));
    }
    if (values["api"] != "azlua1" || !valid_id(values["id"])) throw std::runtime_error("Expected api=azlua1 and a valid mod ID");
    Manifest m; m.id = values["id"]; m.name = values["name"].empty() ? m.id : values["name"];
    m.version = values["version"]; m.entry = values["entry"]; m.description = values["description"]; m.directory = directory;
    if (!m.entry.ends_with(".lua") || !fs::is_regular_file(child(directory, m.entry))) throw std::runtime_error("Lua entry missing");
    if (values["enabled"] != "true" && values["enabled"] != "false") throw std::runtime_error("enabled must be true or false");
    m.enabled = values["enabled"] == "true";
    if (!values["depends"].empty()) {
        std::istringstream deps(values["depends"]); std::string dep; std::set<std::string> seen;
        while (std::getline(deps, dep, ',')) {
            dep = trim(dep); if (!valid_id(dep) || dep == m.id || !seen.insert(dep).second || seen.size() > 32) throw std::runtime_error("Invalid mod dependency");
            m.depends.push_back(dep);
        }
    } return m;
}
inline std::vector<Manifest> discover(const fs::path& root) {
    std::vector<Manifest> result; std::set<std::string> ids; fs::create_directories(root / L"mods");
    for (auto& e : fs::directory_iterator(root / L"mods")) {
        if (!e.is_directory() || !fs::is_regular_file(e.path() / L"mod.ini")) continue;
        auto m = manifest(e.path()); if (!ids.insert(m.id).second) throw std::runtime_error("Duplicate mod ID: " + m.id);
        m.enabled = GetPrivateProfileIntW(L"mods", path(m.id).c_str(), m.enabled ? 1 : 0, (root / L"enabled.ini").c_str()) != 0;
        result.push_back(std::move(m));
    }
    std::sort(result.begin(), result.end(), [](const auto& a, const auto& b) { return a.id < b.id; }); return result;
}
}
