@echo off
echo Building Ocean Unity Plugin (x64)...

REM 创建构建目录
if not exist build mkdir build
cd build

REM 配置CMake项目
cmake -G "Visual Studio 16 2019" -A x64 ..

REM 构建项目
cmake --build . --config Release

REM 复制生成的DLL到Unity插件目录
if exist "lib\Release\Ocean.dll" (
    copy "lib\Release\Ocean.dll" "..\..\Assets\Plugin\x86_64\Ocean.dll"
    echo DLL copied to Unity plugin directory
) else (
    echo Error: DLL not found!
)

cd ..
echo Build completed!
pause 