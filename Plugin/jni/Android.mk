# Android.mk
LOCAL_PATH := $(call my-dir)

# 清理所有变量
include $(CLEAR_VARS)

# 设置模块名称
LOCAL_MODULE := Ocean

# 添加源文件 - 正确路径指向src目录
LOCAL_SRC_FILES := \
    ../Ocean.cpp \
    ../src/fft.cc \
    ../src/complex.cc \
    ../src/vector.cc

# 添加头文件路径 - 包含src目录
LOCAL_C_INCLUDES := \
    $(LOCAL_PATH) \
    $(LOCAL_PATH)/.. \
    $(LOCAL_PATH)/../src

# 设置C++标准
LOCAL_CPPFLAGS := -std=c++11

# 设置编译选项
LOCAL_CFLAGS := -O3 -DNDEBUG
LOCAL_CPPFLAGS += -O3 -DNDEBUG

# 链接系统库
LOCAL_LDLIBS := -llog -landroid -lGLESv2

# 构建共享库
include $(BUILD_SHARED_LIBRARY)