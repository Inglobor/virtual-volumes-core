#pragma once

#if defined(OS_NT)
	#pragma message("Compiling for Windows")

	#define WIN32_LEAN_AND_MEAN 

	#include <windows.h>

	typedef PVOID64 THANDLE_TYPE;
	typedef LPSTR TRAW_STRING_PTR;
	typedef PCHAR TBYTE_ARRAY;
	// typedef const PCHAR TCONST_BYTE_ARRAY;
	typedef char const * TCONST_BYTE_ARRAY;

	#define API_EXPORT __declspec(dllexport)
#elif defined(OS_LINUX) || defined(OS_OSX)
	// #pragma message("Compiling for Linux")

	#include <pthread.h>

	typedef void *THANDLE_TYPE;
	typedef char const * const TRAW_STRING_PTR;
	typedef char* TBYTE_ARRAY;
	typedef char const* TCONST_BYTE_ARRAY;

	#define API_EXPORT
	#define sprintf_s(buf, ...) snprintf((buf), sizeof(buf), __VA_ARGS__)
	#define InterlockedIncrement(x) __sync_fetch_and_add(x, 1)
	#define InterlockedExchange(address, value) *address = value
#else
	#pragma error("Unexpected platform")
#endif

typedef const char* TRAW_WRITE_BYTE_PTR;
typedef char* TRAW_READ_BYTE_PTR;

#define UNUSED_VARIABLE(x) (void) (x)

class Lock
{
private:
#if defined(OS_NT)
	HANDLE m_Handle = INVALID_HANDLE_VALUE;
#elif defined(OS_LINUX) || defined(OS_OSX)
	pthread_mutex_t m_Lock;
#endif

public:
	Lock();
	~Lock();

	bool Acquire();
	void Release();
};

extern "C"
{
	typedef int(*T_ModuleApi_IsCancelledCallback)();
}