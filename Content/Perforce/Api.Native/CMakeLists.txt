cmake_minimum_required(VERSION 3.25)	# For `if(LINUX)`

include(FetchContent)

if (APPLE AND NOT CMAKE_OSX_ARCHITECTURES)
    set(CMAKE_OSX_ARCHITECTURES "arm64;x86_64" CACHE STRING "Build architectures for macOS" FORCE)
endif()

project(WW.VV.Content.Perforce.Api.Native)

## Ensure inputs

if(NOT CMAKE_BUILD_TYPE)
    set(CMAKE_BUILD_TYPE "Debug" CACHE STRING "Choose the type of build." FORCE)
endif()

## Fetch external dependencies - prebuilt packages for P4 API and for OpenSSL it was built against

# Package URLs
if(APPLE)
	set(P4API_URL "https://github.com/Inglobor/p4-cli-api-25.2/releases/download/v0.1.0/p4api-2025.2.3086021-static-macosx120u.tar.gz")
	set(OPENSSL_URL "https://github.com/Inglobor/p4-cli-api-25.2/releases/download/v0.1.0/openssl-3.5.9-static-macosx12u.tar.gz")
elseif(LINUX)
	set(P4API_URL "https://github.com/Inglobor/p4-cli-api-25.2/releases/download/v0.1.0/p4api-2025.2.3086021-static-linux26x86_64.tar.gz")
	set(OPENSSL_URL "https://github.com/Inglobor/p4-cli-api-25.2/releases/download/v0.1.0/openssl-3.5.9-static-linux-x86_64.tar.gz")
elseif(WIN32)
	set(P4API_URL "https://github.com/Inglobor/p4-cli-api-25.2/releases/download/v0.1.0/p4api-2025.2.3086021-static-windows-x86_64.tar.gz")
	set(OPENSSL_URL "https://github.com/Inglobor/p4-cli-api-25.2/releases/download/v0.1.0/openssl-3.5.9-static-windows-x86_64.tar.gz")
endif()

# Auth headers for the time being as repo is private
set(AUTH_HEADERS "")

if(DEFINED ENV{P4_GITHUB_PAT})
	list(APPEND AUTH_HEADERS 
		"Authorization: token $ENV{P4_GITHUB_PAT}"
		"Accept: application/octet-stream"
	)
endif()

FetchContent_Declare(
	p4api-package
	URL ${P4API_URL}
	DOWNLOAD_EXTRACT_TIMESTAMP TRUE
	HTTP_HEADER ${AUTH_HEADERS}
)
FetchContent_MakeAvailable(p4api-package)

FetchContent_Declare(
	openssl-package
	URL ${OPENSSL_URL}
	DOWNLOAD_EXTRACT_TIMESTAMP TRUE
	HTTP_HEADER ${AUTH_HEADERS}
)
FetchContent_MakeAvailable(openssl-package)

# Pseudo-target for the P4 API and its dependencies
add_library(P4Api INTERFACE IMPORTED GLOBAL)

set_target_properties(P4Api PROPERTIES
	INTERFACE_INCLUDE_DIRECTORIES "${p4api-package_SOURCE_DIR}/include/p4"
)

if(APPLE)
	find_library(FOUNDATION_FRAMEWORK Foundation REQUIRED)
	find_library(APPKIT_FRAMEWORK AppKit REQUIRED)
	find_library(SECURITY_FRAMEWORK Security REQUIRED)

	target_link_libraries(P4Api
		INTERFACE 
			${p4api-package_SOURCE_DIR}/lib/$<CONFIG>/libclient.a
			${p4api-package_SOURCE_DIR}/lib/$<CONFIG>/librpc.a
			${p4api-package_SOURCE_DIR}/lib/$<CONFIG>/libsupp.a
			${p4api-package_SOURCE_DIR}/lib/$<CONFIG>/libp4script_c.a
			${openssl-package_SOURCE_DIR}/lib/libssl.a
			${openssl-package_SOURCE_DIR}/lib/libcrypto.a
			${FOUNDATION_FRAMEWORK}
			${APPKIT_FRAMEWORK}
			${SECURITY_FRAMEWORK}
	)
elseif(LINUX)
	find_package(ZLIB REQUIRED)
	find_package(zstd REQUIRED)

	target_link_libraries(P4Api
		INTERFACE 
			${p4api-package_SOURCE_DIR}/lib/$<LOWER_CASE:$<CONFIG>>/libclient.a
			${p4api-package_SOURCE_DIR}/lib/$<LOWER_CASE:$<CONFIG>>/librpc.a
			${p4api-package_SOURCE_DIR}/lib/$<LOWER_CASE:$<CONFIG>>/libsupp.a
			${p4api-package_SOURCE_DIR}/lib/$<LOWER_CASE:$<CONFIG>>/libp4script_c.a
			${openssl-package_SOURCE_DIR}/lib/libssl.a
			${openssl-package_SOURCE_DIR}/lib/libcrypto.a
			zstd
			jitterentropy
			z
	)
elseif(WIN32)
	target_link_libraries(P4Api
		INTERFACE 
			${p4api-package_SOURCE_DIR}/lib/$<CONFIG>/libclient.lib
			${p4api-package_SOURCE_DIR}/lib/$<CONFIG>/librpc.lib
			${p4api-package_SOURCE_DIR}/lib/$<CONFIG>/libsupp.lib
			${p4api-package_SOURCE_DIR}/lib/$<CONFIG>/libp4script_c.lib

			${openssl-package_SOURCE_DIR}/lib/$<CONFIG>/libssl.lib
			${openssl-package_SOURCE_DIR}/lib/$<CONFIG>/libcrypto.lib

			ws2_32.lib
			crypt32.lib
	)
endif()

## Actual target
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

add_library(WW.VV.Content.Perforce.Api.Native SHARED)

set_target_properties(WW.VV.Content.Perforce.Api.Native PROPERTIES 
    POSITION_INDEPENDENT_CODE ON
    CXX_EXTENSIONS OFF
)

target_compile_features(WW.VV.Content.Perforce.Api.Native PRIVATE cxx_std_17)

target_sources(WW.VV.Content.Perforce.Api.Native
	PRIVATE
		Connection.cpp
		Core.cpp
		GlobalContext.cpp
		Platform.cpp
		PrintClient.cpp
		TransientFileSys.cpp
		dllmain.cpp
)

target_link_libraries(WW.VV.Content.Perforce.Api.Native
	PRIVATE
		P4Api
)

if(CMAKE_BUILD_TYPE STREQUAL "Debug")
    message(STATUS "Building in DEBUG mode (no optimizations, debug symbols)")
    
	target_compile_definitions(WW.VV.Content.Perforce.Api.Native PRIVATE DEBUG_MODE=1)
else()
    message(STATUS "Building in RELEASE mode (high optimizations)")
endif()

# Platform-specific configuration
if(APPLE)
	target_compile_definitions(WW.VV.Content.Perforce.Api.Native
		PRIVATE OS_OSX
	)

	set_target_properties(WW.VV.Content.Perforce.Api.Native PROPERTIES
		PREFIX ""

		LIBRARY_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/artifacts/MacOS/$<CONFIG>"
		RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/artifacts/MacOS/$<CONFIG>"
		ARCHIVE_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/artifacts/MacOS/$<CONFIG>"
	)

    target_link_options(WW.VV.Content.Perforce.Api.Native PRIVATE "LINKER:-undefined,error")
elseif(LINUX)
	target_compile_definitions(WW.VV.Content.Perforce.Api.Native
		PRIVATE OS_LINUX
	)

	set_target_properties(WW.VV.Content.Perforce.Api.Native PROPERTIES
		PREFIX ""

		LIBRARY_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/artifacts/Linux/$<CONFIG>"
		RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/artifacts/Linux/$<CONFIG>"
		ARCHIVE_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/artifacts/Linux/$<CONFIG>"
	)

	# Ensure everything is resolved
    target_link_options(WW.VV.Content.Perforce.Api.Native PRIVATE "LINKER:--no-undefined")
elseif(WIN32)
	target_compile_definitions(WW.VV.Content.Perforce.Api.Native
		PRIVATE OS_NT
	)

	set_target_properties(WW.VV.Content.Perforce.Api.Native PROPERTIES
		PREFIX ""

		LIBRARY_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/artifacts/win-x64/$<CONFIG>"
		RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/artifacts/win-x64/$<CONFIG>"
		ARCHIVE_OUTPUT_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/artifacts/win-x64/$<CONFIG>"
	)
endif()
