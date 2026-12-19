#include "vm.hpp"
extern "C" {
#include "lualib.h"
}
namespace azml {
namespace {
VM& vm(lua_State* l) { return **static_cast<VM**>(lua_getextraspace(l)); }
void budget(lua_State* l,lua_Debug*) { if(GetTickCount64()>vm(l).deadline)luaL_error(l,"Lua callback exceeded its 100 ms execution budget"); }
int host_log(lua_State* l) { const char* id=luaL_checkstring(l,1);const char* text=luaL_checkstring(l,2);vm(l).log(id,text);return 0; }
int host_report(lua_State* l) { const char* id=luaL_checkstring(l,1);const char* state=luaL_checkstring(l,2);const char* message=luaL_optstring(l,3,"");vm(l).statuses[id]={state,message};return 0; }
int host_registry_body(lua_State* l) {
    auto& v=vm(l);v.registry=discover(v.root);lua_newtable(l);int index=0;
    for(const auto& m:v.registry) {
        lua_newtable(l);
        for(auto pair:{std::pair{"id",m.id},std::pair{"name",m.name},std::pair{"version",m.version},std::pair{"entry",m.entry}}) {
            lua_pushlstring(l,pair.second.data(),pair.second.size());lua_setfield(l,-2,pair.first);
        }
        lua_pushboolean(l,m.enabled);lua_setfield(l,-2,"enabled");lua_newtable(l);int dep=0;
        for(auto& d:m.depends){lua_pushstring(l,d.c_str());lua_rawseti(l,-2,++dep);}lua_setfield(l,-2,"depends");lua_rawseti(l,-2,++index);
    }return 1;
}
const Manifest& owner(VM& v,const char* id) { for(auto& m:v.registry)if(m.id==id)return m;throw std::runtime_error("Unknown mod owner"); }
int host_read_body(lua_State* l) {
    const char* id=luaL_checkstring(l,1);const char* relative=luaL_checkstring(l,2);
    const auto& m=owner(vm(l),id);auto text=read(child(m.directory,relative));lua_pushlstring(l,text.data(),text.size());return 1;
}
int host_state_body(lua_State* l) {
    const char* id=luaL_checkstring(l,1);const char* relative=luaL_checkstring(l,2);size_t size=0;const char* text=luaL_checklstring(l,3,&size);
    if(!valid_id(id)||size>4*1024*1024)throw std::runtime_error("Invalid state output");owner(vm(l),id);
    auto out=child(vm(l).root/L"state"/path(id),relative);atomic_write(out,std::string(text,size));return 0;
}
int host_config_body(lua_State* l) {
    const char* id=luaL_checkstring(l,1);const char* key=luaL_checkstring(l,2);const char* fallback=luaL_optstring(l,3,"");
    owner(vm(l),id);if(!valid_id(id)||!valid_id(key))throw std::runtime_error("Invalid configuration ID/key");
    auto file=vm(l).root/L"config"/(path(id).wstring()+L".ini");wchar_t value[4096]{};
    auto wide_key=path(key).wstring(), wide_default=path(fallback).wstring();
    GetPrivateProfileStringW(L"options",wide_key.c_str(),wide_default.c_str(),value,4096,file.c_str());
    auto text=utf8(value);lua_pushlstring(l,text.data(),text.size());return 1;
}
int host_key(lua_State* l) {
    int vk=static_cast<int>(luaL_checkinteger(l,1));DWORD foreground=0;GetWindowThreadProcessId(GetForegroundWindow(),&foreground);
    lua_pushboolean(l,vk>=1&&vk<=255&&foreground==GetCurrentProcessId()&&(GetAsyncKeyState(vk)&0x8000));return 1;
}
template<int (*Body)(lua_State*)>int safe(lua_State* l) {
    try{return Body(l);}catch(const std::exception& e){lua_pushstring(l,e.what());}return lua_error(l);
}
}
VM::~VM(){if(lua)lua_close(lua);}
void VM::log(const std::string& owner,const std::string& text) {
    std::lock_guard lock(gate);fs::create_directories(root/L"logs");
    std::ofstream out(root/L"logs"/(L"azlua-"+std::to_wstring(GetCurrentProcessId())+L".log"),std::ios::app|std::ios::binary);
    SYSTEMTIME time{};GetLocalTime(&time);char prefix[96]{};
    sprintf_s(prefix,"%04u-%02u-%02u %02u:%02u:%02u [%lu] ",time.wYear,time.wMonth,time.wDay,time.wHour,time.wMinute,time.wSecond,GetCurrentThreadId());
    out<<prefix<<'['<<owner<<"] "<<text<<'\n';
}
void VM::status(const std::string& runtime) noexcept {
    try {
    std::ostringstream out;out<<"{\"schema\":1,\"pid\":"<<GetCurrentProcessId()<<",\"main_thread\":"<<main_thread<<",\"runtime\":"<<json(runtime)<<",\"mods\":[";
    bool first=true;for(auto& [id,state]:statuses){if(!first)out<<',';first=false;out<<"{\"id\":"<<json(id)<<",\"state\":"<<json(state.state)<<",\"message\":"<<json(state.message)<<'}';}
    out<<"]}";atomic_write(root/L"status.json",out.str());
    }catch(const std::exception& e){
        // Telemetry readers may briefly deny rename. A missing status receipt
        // must never terminate Lua callbacks or prevent character restoration.
        auto now=GetTickCount64();
        if(!last_status_warning||now-last_status_warning>=5000){
            last_status_warning=now;
            try{log("status",std::string("STATUS_WRITE_DEFERRED ")+e.what());}catch(...){}
        }
    }catch(...){}
}
bool VM::execute(const std::string& source,const std::string& chunk,int results) {
    deadline=GetTickCount64()+100;
    int before=lua_gettop(lua);
    if(luaL_loadbufferx(lua,source.data(),source.size(),chunk.c_str(),"t")!=LUA_OK||lua_pcall(lua,0,results,0)!=LUA_OK){
        const char* message=lua_tostring(lua,-1);log("lua",message?message:"Unknown Lua error");lua_settop(lua,before);return false;
    }return true;
}
void VM::start() {
    main_thread=GetCurrentThreadId();lua=luaL_newstate();if(!lua)throw std::runtime_error("Lua VM allocation failed");
    *static_cast<VM**>(lua_getextraspace(lua))=this;
    // Modules get separate environments; no operating-system or native-library loaders.
    for(auto entry:{std::pair{"_G",luaopen_base},std::pair{"table",luaopen_table},std::pair{"string",luaopen_string},
        std::pair{"math",luaopen_math},std::pair{"utf8",luaopen_utf8},std::pair{"coroutine",luaopen_coroutine}}){luaL_requiref(lua,entry.first,entry.second,1);lua_pop(lua,1);}
    lua_sethook(lua,budget,LUA_MASKCOUNT,10000);game.bind(lua);lua_newtable(lua);
#define HOST(name,func) lua_pushcfunction(lua,func);lua_setfield(lua,-2,name)
    HOST("log",host_log);HOST("report",host_report);HOST("registry",safe<host_registry_body>);HOST("read",safe<host_read_body>);
    HOST("write_state",safe<host_state_body>);HOST("config",safe<host_config_body>);HOST("key_down",host_key);
#undef HOST
    lua_setglobal(lua,"__AZML_HOST");
    if(!execute(read(root/L"runtime"/L"bootstrap.lua"),"@azlua/bootstrap"))throw std::runtime_error("Lua lifecycle bootstrap failed");
    started=true;last_tick=GetTickCount64();log("runtime","LUA_READY Lua 5.4 modules initialized on Unity main thread");status("ready");
}
void VM::tick() {
    if(failed)return;
    try{
        if(!started)start();
        if(GetCurrentThreadId()!=main_thread)throw std::runtime_error("Tick arrived on a different thread");
        auto now=GetTickCount64();double dt=static_cast<double>(now-last_tick)/1000.0;last_tick=now;deadline=now+100;
        int top=lua_gettop(lua);lua_getglobal(lua,"__AZML_TICK");lua_pushnumber(lua,dt);
        if(lua_pcall(lua,1,0,0)!=LUA_OK){const char* error=lua_tostring(lua,-1);throw std::runtime_error(error?error:"Lua tick failed");}lua_settop(lua,top);
        if(now-last_status>=500){status("ready");last_status=now;}
    }catch(const std::exception& e){failed=true;log("runtime",std::string("FAILED ")+e.what());status("failed");}
}
}
