#include "game.hpp"
#include <cstring>
#include <limits>

namespace azml {
Game game;
bool Game::connect() {
    assembly = GetModuleHandleW(L"GameAssembly.dll"); if (!assembly) return false;
#define API(member, symbol) member = reinterpret_cast<decltype(member)>(GetProcAddress(assembly, symbol)); if (!member) throw std::runtime_error("Missing " symbol)
    API(domain_get,"il2cpp_domain_get"); API(thread_attach,"il2cpp_thread_attach"); API(thread_detach,"il2cpp_thread_detach");
    API(domain_assemblies,"il2cpp_domain_get_assemblies"); API(assembly_image,"il2cpp_assembly_get_image");
    API(image_name,"il2cpp_image_get_name"); API(image_class_count,"il2cpp_image_get_class_count"); API(image_class,"il2cpp_image_get_class");
    API(class_from_name,"il2cpp_class_from_name"); API(class_name,"il2cpp_class_get_name"); API(class_namespace,"il2cpp_class_get_namespace");
    API(class_parent,"il2cpp_class_get_parent"); API(class_value,"il2cpp_class_is_valuetype"); API(class_enum,"il2cpp_class_is_enum");
    API(enum_base,"il2cpp_class_enum_basetype"); API(class_type,"il2cpp_class_get_type"); API(class_from_type,"il2cpp_class_from_type");
    API(class_methods,"il2cpp_class_get_methods"); API(class_fields,"il2cpp_class_get_fields"); API(class_field,"il2cpp_class_get_field_from_name");
    API(field_name,"il2cpp_field_get_name"); API(field_type,"il2cpp_field_get_type"); API(field_flags,"il2cpp_field_get_flags");
    API(field_object,"il2cpp_field_get_value_object"); API(field_set,"il2cpp_field_set_value"); API(field_static_set,"il2cpp_field_static_set_value");
    API(method_name,"il2cpp_method_get_name"); API(method_flags,"il2cpp_method_get_flags"); API(method_count,"il2cpp_method_get_param_count");
    API(method_param,"il2cpp_method_get_param"); API(method_return,"il2cpp_method_get_return_type"); API(method_class,"il2cpp_method_get_class");
    API(type_name,"il2cpp_type_get_name"); API(type_kind,"il2cpp_type_get_type"); API(type_byref,"il2cpp_type_is_byref"); API(free_memory,"il2cpp_free");
    API(invoke,"il2cpp_runtime_invoke"); API(object_class,"il2cpp_object_get_class"); API(object_unbox,"il2cpp_object_unbox"); API(object_new,"il2cpp_object_new");
    API(string_new,"il2cpp_string_new"); API(string_length,"il2cpp_string_length"); API(string_chars,"il2cpp_string_chars");
    API(root_new,"il2cpp_gchandle_new"); API(root_target,"il2cpp_gchandle_get_target"); API(root_free,"il2cpp_gchandle_free");
    API(format_exception,"il2cpp_format_exception");
#undef API
    return domain_get() != nullptr;
}
std::string Game::type(const void* value) const {
    char* text = type_name(value); std::string result = text ? text : "?"; if (text) free_memory(text); return result;
}
std::string Game::name(void* klass) const { return std::string(class_namespace(klass)) + "." + class_name(klass); }
std::vector<void*> Game::classes() const {
    size_t count = 0; auto list = domain_assemblies(domain_get(), &count); std::vector<void*> result;
    if (!list || count > 4096) return result;
    for (size_t i = 0; i < count; ++i) {
        auto image = assembly_image(list[i]); size_t total = image_class_count(image);
        if (total > 200000) throw std::runtime_error("Invalid IL2CPP class count");
        for (size_t j = 0; j < total; ++j) if (auto c = image_class(image, j)) result.push_back(c);
    } return result;
}
void* Game::find(const std::string& image, const std::string& ns, const std::string& klass) const {
    size_t count = 0; auto list = domain_assemblies(domain_get(), &count); void* found = nullptr;
    if (!list || count > 4096) return nullptr;
    for (size_t i = 0; i < count; ++i) {
        auto img = assembly_image(list[i]); if (!image.empty() && image != image_name(img)) continue;
        auto c=class_from_name(img, ns.c_str(), klass.c_str());
        // Some HybridCLR data types are visible through image enumeration before
        // the image name lookup cache contains them.
        if(!c){size_t total=image_class_count(img);if(total>200000)throw std::runtime_error("Invalid IL2CPP class count");
            for(size_t j=0;j<total;++j){auto candidate=image_class(img,j);if(candidate&&ns==class_namespace(candidate)&&klass==class_name(candidate)){c=candidate;break;}}}
        if (c) {
            if (found && found != c) throw std::runtime_error("Ambiguous class; specify assembly"); found = c;
        }
    } return found;
}
void Game::dump(const fs::path& file) const {
    std::ostringstream out;
    for (auto c : classes()) {
        const auto full = name(c); std::string lower = full;
        std::transform(lower.begin(), lower.end(), lower.begin(), [](unsigned char a){return static_cast<char>(tolower(a));});
        bool relevant = false;
        for (auto key : {"character", "hero", "role", "trial", "squad", "team", "party", "avatar", "roster", "luamanager", "luaenv", "updatesource", "yooassetsdriver"})
            if (lower.find(key) != lower.npos) relevant = true;
        if (!relevant || lower.starts_with("system.") || lower.starts_with("unityengine.") || lower.starts_with("magicacloth")) continue;
        out << "\nCLASS " << full << '\n';
        void* it = nullptr;
        while (auto f = class_fields(c, &it)) out << "FIELD " << field_name(f) << ": " << type(field_type(f)) << '\n';
        it = nullptr;
        while (auto m = class_methods(c, &it)) {
            uint32_t flags = 0; bool stat = (method_flags(m, &flags) & 0x10) != 0;
            out << (stat ? "STATIC " : "METHOD ") << method_name(m) << '(';
            for (uint32_t i = 0; i < method_count(m); ++i) { if (i) out << ", "; out << type(method_param(m, i)); }
            out << ") -> " << type(method_return(m)) << '\n';
        }
    } atomic_write(file, out.str());
}
void* Game::tick_method() const {
    for (auto descriptor : {std::pair{"Lens.Framework", "UpdateSource"}, std::pair{"YooAsset", "YooAssetsDriver"}}) {
        auto c = find("", descriptor.first, descriptor.second); if (!c) continue; void* it = nullptr;
        while (auto m = class_methods(c, &it)) {
            if (std::strcmp(method_name(m), "Update") || method_count(m) != 0 || type(method_return(m)) != "System.Void") continue;
            uint32_t impl = 0; if (method_flags(m, &impl) & 0x10) continue;
            return const_cast<void*>(m);
        }
    } return nullptr;
}

namespace {
struct Managed { uint32_t handle; void* klass; bool is_class; };
Managed* managed(lua_State* l, int at) { return static_cast<Managed*>(luaL_checkudata(l, at, "AZML.Managed")); }
void* object(Managed* value) { return value->is_class ? nullptr : game.root_target(value->handle); }
void* klass(Managed* value) { auto obj = object(value); return value->is_class ? value->klass : obj ? game.object_class(obj) : nullptr; }
void push_class(lua_State* l, void* c) {
    if (!c) { lua_pushnil(l); return; }
    auto p = static_cast<Managed*>(lua_newuserdatauv(l, sizeof(Managed), 0)); *p = {0, c, true}; luaL_setmetatable(l, "AZML.Managed");
}
void push_object(lua_State* l, void* obj) {
    if (!obj) { lua_pushnil(l); return; }
    auto c = game.object_class(obj); auto kind = game.type_kind(game.class_type(c));
    if (game.class_enum(c)) kind = game.type_kind(game.enum_base(c));
    void* data = game.class_value(c) ? game.object_unbox(obj) : nullptr;
    switch (kind) {
        case 2: lua_pushboolean(l, *static_cast<bool*>(data)); return;
        case 4: lua_pushinteger(l, *static_cast<int8_t*>(data)); return;
        case 5: lua_pushinteger(l, *static_cast<uint8_t*>(data)); return;
        case 6: lua_pushinteger(l, *static_cast<int16_t*>(data)); return;
        case 3: case 7: lua_pushinteger(l, *static_cast<uint16_t*>(data)); return;
        case 8: lua_pushinteger(l, *static_cast<int32_t*>(data)); return;
        case 9: lua_pushinteger(l, *static_cast<uint32_t*>(data)); return;
        case 10: lua_pushinteger(l, *static_cast<int64_t*>(data)); return;
        case 11: { auto value = *static_cast<uint64_t*>(data); if (value > INT64_MAX) throw std::runtime_error("UInt64 exceeds Lua integer range"); lua_pushinteger(l, value); return; }
        case 12: lua_pushnumber(l, *static_cast<float*>(data)); return;
        case 13: lua_pushnumber(l, *static_cast<double*>(data)); return;
        case 14: { auto text = utf8(std::wstring_view(game.string_chars(obj), game.string_length(obj))); lua_pushlstring(l, text.data(), text.size()); return; }
        default: break;
    }
    uint32_t handle = game.root_new(obj, false); if (!handle) throw std::runtime_error("Managed GC rooting failed");
    auto value = static_cast<Managed*>(lua_newuserdatauv(l, sizeof(Managed), 0)); *value = {handle, nullptr, false}; luaL_setmetatable(l, "AZML.Managed");
}
int collect(lua_State* l) { auto value = managed(l, 1); if (value->handle && game.root_free) game.root_free(value->handle); value->handle = 0; return 0; }
int tostring(lua_State* l) { try { auto c = klass(managed(l,1)); auto text = c ? game.name(c) : "expired managed object"; lua_pushlstring(l,text.data(),text.size()); return 1; } catch (...) { lua_pushliteral(l,"managed object"); return 1; } }
template<int (*Body)(lua_State*)> int guarded(lua_State* l) {
    try { if (!game.domain_get) throw std::runtime_error("Game API unavailable in standalone Lua tests"); return Body(l); }
    catch (const std::exception& e) { lua_pushstring(l, e.what()); }
    return lua_error(l);
}
int find_class(lua_State* l) {
    const char* ns = luaL_checkstring(l,1); const char* name = luaL_checkstring(l,2); const char* image = luaL_optstring(l,3,"");
    push_class(l, game.find(image, ns, name)); return 1;
}
int class_of(lua_State* l) { push_class(l,klass(managed(l,1))); return 1; }
int search(lua_State* l) {
    const char* pattern = luaL_checkstring(l,1); lua_newtable(l); int index = 0;
    for (auto c : game.classes()) if (game.name(c).find(pattern) != std::string::npos) { push_class(l,c); lua_rawseti(l,-2,++index); }
    return 1;
}
int methods(lua_State* l) {
    auto c = klass(managed(l,1)); lua_newtable(l); int index = 0;
    for (int level = 0; c && level < 12; ++level, c = game.class_parent(c)) {
        void* it = nullptr;
        while (auto m = game.class_methods(c,&it)) {
            lua_newtable(l); lua_pushstring(l,game.method_name(m)); lua_setfield(l,-2,"name");
            auto ret = game.type(game.method_return(m)); lua_pushstring(l,ret.c_str()); lua_setfield(l,-2,"returns");
            uint32_t flags=0; lua_pushboolean(l,(game.method_flags(m,&flags)&0x10)!=0); lua_setfield(l,-2,"static");
            lua_newtable(l); for (uint32_t i=0;i<game.method_count(m);++i) { auto t=game.type(game.method_param(m,i));lua_pushstring(l,t.c_str());lua_rawseti(l,-2,i+1); }
            lua_setfield(l,-2,"params"); lua_rawseti(l,-2,++index);
        }
    } return 1;
}
int fields(lua_State* l) {
    auto c=klass(managed(l,1));lua_newtable(l);int index=0;
    for(int level=0;c&&level<32;++level,c=game.class_parent(c)){
        void* it=nullptr;
        while(auto f=game.class_fields(c,&it)){
            lua_newtable(l);lua_pushstring(l,game.field_name(f));lua_setfield(l,-2,"name");
            auto type=game.type(game.field_type(f));lua_pushstring(l,type.c_str());lua_setfield(l,-2,"type");
            lua_pushboolean(l,(game.field_flags(f)&0x10)!=0);lua_setfield(l,-2,"static");
            lua_rawseti(l,-2,++index);
        }
    }return 1;
}
int reflection_type(lua_State* l) {
    auto c=klass(managed(l,1));if(!c)throw std::runtime_error("Managed class unavailable");
    auto get_object=reinterpret_cast<void*(*)(const void*)>(GetProcAddress(game.assembly,"il2cpp_type_get_object"));
    if(!get_object)throw std::runtime_error("Managed reflection type export unavailable");
    push_object(l,get_object(game.class_type(c)));return 1;
}
const void* resolve(lua_State* l, void* c, const char* name, int sig) {
    luaL_checktype(l,sig,LUA_TTABLE); size_t count = lua_rawlen(l,sig);
    for (int level=0;c && level<32;++level,c=game.class_parent(c)) {
        void* it=nullptr; const void* found=nullptr;
        while (auto m=game.class_methods(c,&it)) {
            if (std::strcmp(game.method_name(m),name) || game.method_count(m)!=count) continue;
            bool equal=true;
            for (uint32_t i=0;i<count;++i) { lua_rawgeti(l,sig,i+1); auto wanted=lua_tostring(l,-1); if (!wanted || game.type(game.method_param(m,i))!=wanted) equal=false;lua_pop(l,1); }
            if (equal) { if(found)throw std::runtime_error("Ambiguous method signature");found=m; }
        } if(found)return found;
    } throw std::runtime_error(std::string("Method signature unavailable: ")+name);
}
struct Arg { uint64_t bits = 0; double real = 0; float single = 0; void* ref = nullptr; uint32_t root = 0; ~Arg(){if(root)game.root_free(root);} };
void* argument(lua_State* l, int at, const void* type, Arg& out) {
    if (game.type_byref(type)) throw std::runtime_error("By-reference parameters require a dedicated game adapter");
    int kind=game.type_kind(type); auto c=game.class_from_type(type);
    if(c && game.class_enum(c))kind=game.type_kind(game.enum_base(c));
    if(kind>=2 && kind<=11) {
        if(kind==2) { if(!lua_isboolean(l,at))throw std::runtime_error("Expected boolean");out.bits=lua_toboolean(l,at); }
        else {
            int valid=0; auto integer=lua_tointegerx(l,at,&valid); if(!valid)throw std::runtime_error("Expected integer");
            int width=kind<=5?8:kind<=7?16:kind<=9?32:64; bool unsign=kind==3||kind==5||kind==7||kind==9||kind==11;
            if(unsign && (integer<0 || (width<64 && static_cast<uint64_t>(integer)>((1ULL<<width)-1))))throw std::runtime_error("Unsigned integer outside managed range");
            if(!unsign && width<64 && (integer<-(1LL<<(width-1)) || integer>((1LL<<(width-1))-1)))throw std::runtime_error("Integer outside managed range");
            out.bits=static_cast<uint64_t>(integer);
        } return &out.bits;
    }
    if(kind==12||kind==13) {
        int valid=0;out.real=lua_tonumberx(l,at,&valid);if(!valid)throw std::runtime_error("Expected number");
        if(kind==12){out.single=static_cast<float>(out.real);return &out.single;}return &out.real;
    }
    if(lua_isnil(l,at)) { if(c&&game.class_value(c))throw std::runtime_error("nil cannot represent a value type");return nullptr; }
    if(kind==14 && lua_type(l,at)==LUA_TSTRING) {
        out.ref=game.string_new(lua_tostring(l,at));out.root=game.root_new(out.ref,false);if(!out.root)throw std::runtime_error("String GC rooting failed");return out.ref;
    }
    auto value=static_cast<Managed*>(luaL_testudata(l,at,"AZML.Managed"));
    if(!value || value->is_class || !(out.ref=object(value)))throw std::runtime_error("Expected managed object");
    auto actual=game.object_class(out.ref);
    auto assignable=reinterpret_cast<bool(*)(void*,void*)>(GetProcAddress(game.assembly,"il2cpp_class_is_assignable_from"));
    if(c && (!assignable || !assignable(c,actual)))throw std::runtime_error("Managed object type mismatch");
    return c&&game.class_value(c)?game.object_unbox(out.ref):out.ref;
}
void* call_method(lua_State* l, const void* m, void* target, int first, int count) {
    if(count>32)throw std::runtime_error("Too many managed arguments");Arg storage[32];void* args[32]{};
    for(int i=0;i<count;++i)args[i]=argument(l,first+i,game.method_param(m,i),storage[i]);
    void* exception=nullptr;void* result=game.invoke(m,target,args,&exception);
    if(exception){uint32_t root=game.root_new(exception,false);char text[8192]{};game.format_exception(exception,text,sizeof(text));if(root)game.root_free(root);throw std::runtime_error(std::string("Managed exception: ")+text);}return result;
}
int invoke_lua(lua_State* l) {
    auto value=managed(l,1);const char* name=luaL_checkstring(l,2);auto m=resolve(l,klass(value),name,3);
    int count=static_cast<int>(game.method_count(m));if(lua_gettop(l)!=count+3)throw std::runtime_error("Argument count does not match signature");
    uint32_t impl=0;bool stat=(game.method_flags(m,&impl)&0x10)!=0;
    if(stat!=value->is_class)throw std::runtime_error("Use a class for static methods and an object for instance methods");
    void* target=object(value);if(target&&game.class_value(game.object_class(target))&&game.class_value(game.method_class(m)))target=game.object_unbox(target);
    push_object(l,call_method(l,m,target,4,count));return 1;
}
int invoke_declared(lua_State* l) {
    auto declaring=managed(l,1);auto target=managed(l,2);
    if(!declaring->is_class||target->is_class)throw std::runtime_error("invoke_on requires a declaring class and an instance");
    auto assignable=reinterpret_cast<bool(*)(void*,void*)>(GetProcAddress(game.assembly,"il2cpp_class_is_assignable_from"));
    if(!assignable||!assignable(declaring->klass,klass(target)))throw std::runtime_error("Instance is not assignable to the declaring class");
    const char* name=luaL_checkstring(l,3);auto m=resolve(l,declaring->klass,name,4);
    int count=static_cast<int>(game.method_count(m));if(lua_gettop(l)!=count+4)throw std::runtime_error("Argument count does not match declared signature");
    uint32_t impl=0;if(game.method_flags(m,&impl)&0x10)throw std::runtime_error("Use invoke for static methods");
    void* obj=object(target);if(obj&&game.class_value(game.object_class(obj))&&game.class_value(game.method_class(m)))obj=game.object_unbox(obj);
    push_object(l,call_method(l,m,obj,5,count));return 1;
}
int create(lua_State* l) {
    auto value=managed(l,1);if(!value->is_class)throw std::runtime_error("Expected class");auto m=resolve(l,value->klass,".ctor",2);
    int count=static_cast<int>(game.method_count(m));if(lua_gettop(l)!=count+2)throw std::runtime_error("Constructor argument count mismatch");
    void* obj=game.object_new(value->klass);if(!obj)throw std::runtime_error("Managed object allocation failed");
    uint32_t handle=game.root_new(obj,false);if(!handle)throw std::runtime_error("Managed allocation GC root failed");
    try { call_method(l,m,game.class_value(value->klass)?game.object_unbox(obj):obj,3,count);push_object(l,obj); }
    catch(...){game.root_free(handle);throw;}game.root_free(handle);return 1;
}
const void* field(Managed* value,const char* name) {
    for(auto c=klass(value);c;c=game.class_parent(c))if(auto f=game.class_field(c,name))return f;
    throw std::runtime_error(std::string("Field unavailable: ")+name);
}
int get_field(lua_State* l) {
    auto value=managed(l,1);auto f=field(value,luaL_checkstring(l,2));bool stat=(game.field_flags(f)&0x10)!=0;
    if(stat!=value->is_class)throw std::runtime_error("Static/instance field mismatch");void* obj=object(value);
    // il2cpp_field_get_value_object uses the boxed object address, including
    // the object header, even when the declaring class is a value type.
    push_object(l,game.field_object(f,obj));return 1;
}
int set_field(lua_State* l) {
    auto value=managed(l,1);auto f=field(value,luaL_checkstring(l,2));auto flags=game.field_flags(f);
    if(flags&0x60)throw std::runtime_error("Cannot write readonly or literal fields");bool stat=(flags&0x10)!=0;
    if(stat!=value->is_class)throw std::runtime_error("Static/instance field mismatch");
    Arg storage;auto t=game.field_type(f);void* arg=argument(l,3,t,storage);auto c=game.class_from_type(t);
    // Field setters take the address of reference values, unlike runtime_invoke arguments.
    void* ref=arg;if(c&&!game.class_value(c))arg=&ref;
    if(stat)game.field_static_set(f,arg);else game.field_set(object(value),f,arg);return 0;
}
}
void Game::bind(lua_State* l) {
    luaL_newmetatable(l,"AZML.Managed");lua_pushcfunction(l,collect);lua_setfield(l,-2,"__gc");lua_pushcfunction(l,tostring);lua_setfield(l,-2,"__tostring");lua_pop(l,1);
    lua_newtable(l);
#define BIND(name, fn) lua_pushcfunction(l,guarded<fn>);lua_setfield(l,-2,name)
    BIND("find",find_class);BIND("find_classes",search);BIND("typeof",class_of);BIND("methods",methods);BIND("fields",fields);BIND("reflection_type",reflection_type);
    BIND("invoke",invoke_lua);BIND("invoke_on",invoke_declared);BIND("new",create);BIND("get",get_field);BIND("set",set_field);
#undef BIND
    lua_setglobal(l,"__AZML_GAME");
}
}
