#include "vm.hpp"
#include "MinHook.h"
#include <atomic>
#include <cstring>
namespace {
HMODULE module = nullptr;
azml::VM* runtime = nullptr;
using Update = void(*)(void*, const void*);
Update original = nullptr;
std::atomic<bool> entered{false};
std::atomic<bool> hooked{false};
void update(void* instance,const void* method) {
    original(instance,method);
    static thread_local bool in_tick=false;
    if(in_tick||!runtime)return;
    in_tick=true;runtime->tick();in_tick=false;
}
DWORD initialize_cpp() {
    try {
        auto root=azml::module_path(module).parent_path();runtime=new azml::VM(root);
        runtime->log("runtime","AzurLuaHost 0.2.2 starting; waiting for IL2CPP");runtime->status("waiting_for_il2cpp");
        wchar_t graphics[32768]{};
        GetPrivateProfileStringW(L"loader",L"graphics_library",L"",graphics,32768,(root/L"loader.ini").c_str());
        if(graphics[0]) {
            HMODULE loaded=LoadLibraryExW(graphics,nullptr,LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR|LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
            runtime->log("graphics",loaded?"APMI_CHAIN_LOADED":("APMI_CHAIN_FAILED win32="+std::to_string(GetLastError())));
        }
        auto deadline=GetTickCount64()+120000;
        while(!azml::game.connect()){if(GetTickCount64()>deadline)throw std::runtime_error("IL2CPP initialization timeout");Sleep(100);}
        void* thread=azml::game.thread_attach(azml::game.domain_get());if(!thread)throw std::runtime_error("IL2CPP thread attach failed");
        struct Detach{void* value;~Detach(){azml::game.thread_detach(value);}} detach{thread};
        void* method=nullptr;
        while(!(method=azml::game.tick_method())){if(GetTickCount64()>deadline)throw std::runtime_error("No supported Unity main-thread Update method");Sleep(500);}
        void* address=nullptr;std::memcpy(&address,method,sizeof(address));
        MEMORY_BASIC_INFORMATION memory{};
        if(!address||!VirtualQuery(address,&memory,sizeof(memory))||memory.State!=MEM_COMMIT||
           !(memory.Protect&(PAGE_EXECUTE|PAGE_EXECUTE_READ|PAGE_EXECUTE_READWRITE|PAGE_EXECUTE_WRITECOPY)))throw std::runtime_error("Invalid Update native method pointer");
        auto init=MH_Initialize();if(init!=MH_OK)throw std::runtime_error(std::string("MinHook initialize: ")+MH_StatusToString(init));
        auto created=MH_CreateHook(address,reinterpret_cast<void*>(update),reinterpret_cast<void**>(&original));
        if(created!=MH_OK)throw std::runtime_error(std::string("Update hook create: ")+MH_StatusToString(created));
        runtime->log("runtime",std::string("MAIN_TICK_HOOK ")+azml::game.name(azml::game.method_class(method))+".Update");
        auto enabled=MH_EnableHook(address);
        if(enabled!=MH_OK){MH_RemoveHook(address);throw std::runtime_error(std::string("Update hook enable: ")+MH_StatusToString(enabled));}
        hooked.store(true);
        runtime->log("runtime","Hook installed; waiting for the first main-thread callback");
        // Metadata inspection runs on this attached worker, never on the Unity frame loop.
        for(int pass=0;pass<3;++pass){
            if(pass)Sleep(15000);
            azml::game.dump(root/L"state"/L"game-api.txt");
            runtime->log("discovery","game-api.txt written; pass="+std::to_string(pass+1));
        }
        return 0;
    }catch(const std::exception& e){if(runtime){runtime->log("runtime",std::string(hooked.load()?"DISCOVERY_FAILED ":"BOOTSTRAP_FAILED ")+e.what());if(!hooked.load())runtime->status("failed");}return 1;}
}
void native_failure(DWORD error) {
    if(runtime){runtime->log("runtime","NATIVE_BOOTSTRAP_EXCEPTION "+std::to_string(error));if(!hooked.load())runtime->status("failed");}
}
DWORD WINAPI initialize(void*) {
    if(entered.exchange(true))return ERROR_ALREADY_INITIALIZED;
    __try{return initialize_cpp();}
    __except(EXCEPTION_EXECUTE_HANDLER){
        native_failure(GetExceptionCode());
        return GetExceptionCode();
    }
}
}
BOOL WINAPI DllMain(HINSTANCE value,DWORD reason,LPVOID) {
    if(reason==DLL_PROCESS_ATTACH){module=value;DisableThreadLibraryCalls(value);HANDLE worker=CreateThread(nullptr,0,initialize,nullptr,0,nullptr);if(worker)CloseHandle(worker);}
    return TRUE;
}
