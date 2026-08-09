cmake_minimum_required(VERSION 3.10)
project(Ocean)

# 设置C++标准
set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

# 使用动态运行时库以避免冲突
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>DLL")

# 设置输出目录
set(CMAKE_RUNTIME_OUTPUT_DIRECTORY ${CMAKE_BINARY_DIR}/bin)
set(CMAKE_LIBRARY_OUTPUT_DIRECTORY ${CMAKE_BINARY_DIR}/lib)

# 添加源文件
set(SOURCES
    Ocean.cpp
    src/fft.cc
    src/complex.cc
    src/vector.cc
)

set(HEADERS
    Ocean.h
    src/fft.h
    src/complex.h
    src/vector.h
)

# 创建动态库
add_library(Ocean SHARED ${SOURCES} ${HEADERS})

# 设置包含目录
target_include_directories(Ocean PRIVATE 
    ${CMAKE_CURRENT_SOURCE_DIR}
    ${CMAKE_CURRENT_SOURCE_DIR}/src
)

# 设置编译选项
if(WIN32)
    target_compile_definitions(Ocean PRIVATE 
        _CRT_SECURE_NO_WARNINGS
        NOMINMAX
        _USE_MATH_DEFINES
    )
    
    # Set output name and linker options
    set_target_properties(Ocean PROPERTIES
        OUTPUT_NAME "Ocean"
        SUFFIX ".dll"
        LINK_FLAGS "/NODEFAULTLIB:LIBCMT"
    )
endif()

# 设置编译器标志
if(MSVC)
    target_compile_options(Ocean PRIVATE 
        /W3
        /utf-8  # 处理UTF-8编码
    )
else()
    target_compile_options(Ocean PRIVATE -Wall -Wextra -pedantic)
endif()

# 调试信息
message(STATUS "Building Ocean Unity Plugin (x64)")
message(STATUS "CMAKE_BUILD_TYPE: ${CMAKE_BUILD_TYPE}")
message(STATUS "OUTPUT_DIRECTORY: ${CMAKE_LIBRARY_OUTPUT_DIRECTORY}")
message(STATUS "Platform: ${CMAKE_GENERATOR_PLATFORM}")
message(STATUS "Architecture: ${CMAKE_SIZEOF_VOID_P}") 