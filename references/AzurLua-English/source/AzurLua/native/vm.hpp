#pragma once
#include "game.hpp"
#include <atomic>
namespace azml {
struct ModStatus { std::string state, message; };
class VM {
public:
    fs::path root;
    lua_State* lua = nullptr;
    std::map<std::string, ModStatus> statuses;
    std::vector<Manifest> registry;
    DWORD main_thread = 0;
    ULONGLONG deadline = 0, last_status = 0, last_tick = 0, last_status_warning = 0;
    bool started = false, failed = false;
    std::mutex gate;
    explicit VM(fs::path value) : root(std::move(value)) {}
    ~VM();
    void log(const std::string& owner, const std::string& text);
    void status(const std::string& runtime) noexcept;
    void start();
    void tick();
    bool execute(const std::string& source, const std::string& chunk, int results = 0);
};
}
