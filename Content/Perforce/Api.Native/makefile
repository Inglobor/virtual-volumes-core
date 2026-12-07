# Makefile for Linux build of VV's P4 Native API module
# Bits inspired by https://stackoverflow.com/questions/48791883/best-practice-for-building-a-make-file/48793058#48793058

# Default target
all :

# Tools
COMPILER = clang
COMPILER = g++
COMPILER = gcc
LINKER = clang
LINKER = g++

# Make args
PLATFORM := Linux
BUILD_CONFIGURATION := debug

PLATFORM_PATHNAME.Linux = Linux
PLATFORM_PATHNAME.MacOS = MacOS
PLATFORM_PATHNAME = ${PLATFORM_PATHNAME.${PLATFORM}}

# P4_SOURCE_DIR_NAME=p4api-2025.2.2907753
P4_SOURCE_DIR_NAME=p4api-2025.2.3086021

P4_LIBPATH_TAIL.debug = gpic
P4_LIBPATH_TAIL.release = pic
P4_LIBPATH_TAIL = ${P4_LIBPATH_TAIL.${BUILD_CONFIGURATION}}

# PLATFORM_P4LIBPATHNAME.Linux = ${P4_SOURCE_DIR_NAME}-openssl3-glibc2.3/lib/Linux26x86_64
# Path to custom build
# PLATFORM_P4LIBPATHNAME.Linux = ${P4_SOURCE_DIR_NAME}/p4-bin/bin.linux26x86_64/${P4_LIBPATH_TAIL}
PLATFORM_P4LIBPATHNAME.Linux = ${P4_SOURCE_DIR_NAME}/lib
# PLATFORM_P4LIBPATHNAME.MacOS = ${P4_SOURCE_DIR_NAME}-openssl3/lib/MacOSX12U
PLATFORM_P4LIBPATHNAME.MacOS = ${P4_SOURCE_DIR_NAME}/p4-bin/bin.macosx120u/${P4_LIBPATH_TAIL}
PLATFORM_P4LIBPATHNAME = ${PLATFORM_P4LIBPATHNAME.${PLATFORM}}

OPENSSL_LIB_PATH_NAME.Linux = 3.5.1/lib/Linux
OPENSSL_LIB_PATH_NAME.MacOS = 3.5.5/lib/darwin64
OPENSSL_LIB_PATH_NAME = ${OPENSSL_LIB_PATH_NAME.${PLATFORM}}

PLATFORM_DEFINE.Linux = OS_LINUX
PLATFORM_DEFINE.MacOS = OS_OSX
PLATFORM_DEFINE = ${PLATFORM_DEFINE.${PLATFORM}}

# Global properties
OUTPUT_DIRECTORY := ${CURDIR}/build/${PLATFORM_PATHNAME}/${BUILD_CONFIGURATION}
ARTIFACT_DIRECTORY := ${CURDIR}/artifacts/${PLATFORM_PATHNAME}/${BUILD_CONFIGURATION}

CXXFLAGS.gcc.debug := -Og -fstack-protector-all
CXXFLAGS.gcc.release := -O3  -DNDEBUG
CXXFLAGS.gcc := -c -g -fpic -Wall -std=c++17 -D_GNU_SOURCE ${CXXFLAGS.gcc.${BUILD_CONFIGURATION}}

CXXFLAGS.clang.debug := -Og -fstack-protector-all
CXXFLAGS.clang.release := -O3 -DNDEBUG
CXXFLAGS.clang := -c -g -fpic -Wall -std=c++17 -D_GNU_SOURCE ${CXXFLAGS.clang.${BUILD_CONFIGURATION}}

SOURCES = GlobalContext.cpp PrintClient.cpp TransientFileSys.cpp Core.cpp dllmain.cpp Platform.cpp Connection.cpp
INCLUDE_DIRECTORIES = -Iapi -I../3rd/${P4_SOURCE_DIR_NAME}/include/p4
OBJECTS = ${SOURCES:%.cpp=${OUTPUT_DIRECTORY}/%.cpp.o}
# LIBRARY_DIRECTORIES = -L ../3rd/${PLATFORM_P4LIBPATHNAME} -L ../3rd/OpenSSL/${OPENSSL_LIB_PATH_NAME}
LIBRARY_DIRECTORIES = -L ../3rd/${PLATFORM_P4LIBPATHNAME} 
# LIBRARIES_P4 = -lclient -lrpc -lsupp -lp4script_cstub
LIBRARIES_P4 = -lclient -lrpc -lsupp -lp4script_c
LIBRARIES_OPENSSL = -lssl -lcrypto

BINARY.Linux = WW.VV.Content.Perforce.Api.Native.so
BINARY.MacOS = WW.VV.Content.Perforce.Api.Native.dylib
BINARY = ${BINARY.${PLATFORM}}

RM = /bin/rm -f
COMPILATION_DEFINES = -D${PLATFORM_DEFINE}

# TMP_SAN_FLAGS = -fsanitize=address -fsanitize=undefined -fno-sanitize-recover=all -fsanitize=float-divide-by-zero -fsanitize=float-cast-overflow -fno-sanitize=null -fno-sanitize=alignment
# TMP_SAN_FLAGS = -fsanitize=memory
# TMP_SAN_FLAGS = -fsanitize=alignment -static-libasan
# -fsanitize=alignment
TMP_SAN_FLAGS = 

CXXFLAGS.Linux = 
CXXFLAGS.MacOS = -arch x86_64 -arch arm64

CXXFLAGS = -c -g -fpic -Wall -Og ${TMP_SAN_FLAGS} -std=c++17 -D_GNU_SOURCE ${COMPILATION_DEFINES}
CXXFLAGS := ${CXXFLAGS.${COMPILER}} ${TMP_SAN_FLAGS} ${COMPILATION_DEFINES} ${CXXFLAGS.${PLATFORM}}

LINKFLAGS.Linux = -Wl,--no-as-needed -lubsan
LINKFLAGS.MacOS = -framework Foundation -framework AppKit -framework Security -arch x86_64 -arch arm64
LINKFLAGS = -Wl,-ldl -shared -std=c++17 ${TMP_SAN_FLAGS} ${LINKFLAGS.${PLATFORM}}

all : ${OUTPUT_DIRECTORY} ${ARTIFACT_DIRECTORY} ${ARTIFACT_DIRECTORY}/${BINARY}

.cpp.o :
	${COMPILER} ${CXXFLAGS} $< ${INCLUDE_DIRECTORIES}

${OUTPUT_DIRECTORY}/%.cpp.o : %.cpp
	${COMPILER} ${CXXFLAGS} $< ${INCLUDE_DIRECTORIES} -o $@

${OUTPUT_DIRECTORY}:
	mkdir -p $@

${ARTIFACT_DIRECTORY}:
	mkdir -p $@

${ARTIFACT_DIRECTORY}/${BINARY} : ${OBJECTS} ${ARTIFACT_DIRECTORY}
	${LINKER} ${LINKFLAGS} ${OBJECTS} ${LIBRARIES_P4} ${LIBRARIES_OPENSSL} ${LIBRARY_DIRECTORIES} -o ${ARTIFACT_DIRECTORY}/${BINARY}

clean :
	- ${RM} ${OBJECTS} ${BINARY}

.PHONY: clean test
