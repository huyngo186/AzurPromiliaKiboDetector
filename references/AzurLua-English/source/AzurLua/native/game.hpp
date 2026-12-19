#pragma once
#include "common.hpp"
extern "C" {
#include "lua.h"
#include "lauxlib.h"
}
namespace azml {
class Game {
public:
    HMODULE assembly = nullptr;
    void* (*domain_get)() = nullptr;
    void* (*thread_attach)(void*) = nullptr;
    void (*thread_detach)(void*) = nullptr;
    const void** (*domain_assemblies)(void*, size_t*) = nullptr;
    void* (*assembly_image)(const void*) = nullptr;
    const char* (*image_name)(void*) = nullptr;
    size_t (*image_class_count)(void*) = nullptr;
    void* (*image_class)(void*, size_t) = nullptr;
    void* (*class_from_name)(void*, const char*, const char*) = nullptr;
    const char* (*class_name)(void*) = nullptr;
    const char* (*class_namespace)(void*) = nullptr;
    void* (*class_parent)(void*) = nullptr;
    bool (*class_value)(void*) = nullptr;
    bool (*class_enum)(void*) = nullptr;
    const void* (*enum_base)(void*) = nullptr;
    const void* (*class_type)(void*) = nullptr;
    void* (*class_from_type)(const void*) = nullptr;
    const void* (*class_methods)(void*, void**) = nullptr;
    const void* (*class_fields)(void*, void**) = nullptr;
    const void* (*class_field)(void*, const char*) = nullptr;
    const char* (*field_name)(const void*) = nullptr;
    const void* (*field_type)(const void*) = nullptr;
    uint32_t (*field_flags)(const void*) = nullptr;
    void* (*field_object)(const void*, void*) = nullptr;
    void (*field_set)(void*, const void*, void*) = nullptr;
    void (*field_static_set)(const void*, void*) = nullptr;
    const char* (*method_name)(const void*) = nullptr;
    uint32_t (*method_flags)(const void*, uint32_t*) = nullptr;
    uint32_t (*method_count)(const void*) = nullptr;
    const void* (*method_param)(const void*, uint32_t) = nullptr;
    const void* (*method_return)(const void*) = nullptr;
    void* (*method_class)(const void*) = nullptr;
    char* (*type_name)(const void*) = nullptr;
    int (*type_kind)(const void*) = nullptr;
    bool (*type_byref)(const void*) = nullptr;
    void (*free_memory)(void*) = nullptr;
    void* (*invoke)(const void*, void*, void**, void**) = nullptr;
    void* (*object_class)(void*) = nullptr;
    void* (*object_unbox)(void*) = nullptr;
    void* (*object_new)(void*) = nullptr;
    void* (*string_new)(const char*) = nullptr;
    int32_t (*string_length)(void*) = nullptr;
    const wchar_t* (*string_chars)(void*) = nullptr;
    uint32_t (*root_new)(void*, bool) = nullptr;
    void* (*root_target)(uint32_t) = nullptr;
    void (*root_free)(uint32_t) = nullptr;
    void (*format_exception)(void*, char*, int) = nullptr;
    bool connect();
    std::string type(const void* value) const;
    std::string name(void* klass) const;
    void* find(const std::string& image, const std::string& ns, const std::string& klass) const;
    std::vector<void*> classes() const;
    void dump(const fs::path& file) const;
    void bind(lua_State* lua);
    void* tick_method() const;
};
extern Game game;
}
