#include "vm.hpp"
#include <iostream>
int wmain(int argc,wchar_t** argv){
    if(argc<2||argc>3)return 2;
    try{
        azml::VM vm{azml::fs::path(argv[1])};
        bool lock_status=argc==3&&std::wstring(argv[2])==L"--lock-status";
        bool disable=argc==3&&!lock_status&&std::wstring(argv[2])!=L"--long-run";
        HANDLE status_reader=INVALID_HANDLE_VALUE;
        int steps=argc==3?80:35;
        for(int i=0;i<steps;++i){
            if(lock_status&&i==5){status_reader=CreateFileW((vm.root/L"status.json").c_str(),GENERIC_READ,FILE_SHARE_READ,nullptr,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,nullptr);if(status_reader==INVALID_HANDLE_VALUE)throw std::runtime_error("Status lock fixture failed");}
            if(lock_status&&i==55){CloseHandle(status_reader);status_reader=INVALID_HANDLE_VALUE;}
            if(disable&&i==30)for(auto& m:vm.registry)WritePrivateProfileStringW(L"mods",azml::path(m.id).c_str(),L"0",(vm.root/L"enabled.ini").c_str());
            vm.tick();Sleep(20);
        }
        if(status_reader!=INVALID_HANDLE_VALUE)CloseHandle(status_reader);
        if(vm.failed)return 3;
        std::cout<<azml::read(vm.root/L"status.json");return 0;
    }catch(const std::exception& e){std::cerr<<e.what();return 1;}
}
