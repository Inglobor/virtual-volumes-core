#include "Platform.h"

#ifdef OS_NT

Lock::Lock()
{
	m_Handle = CreateMutexW(nullptr, FALSE, nullptr);
}

Lock::~Lock()
{
	CloseHandle(m_Handle);
	m_Handle = INVALID_HANDLE_VALUE;
}

bool Lock::Acquire()
{
	DWORD res = WaitForSingleObject(m_Handle, INFINITE);

	if (res == WAIT_FAILED)
	{
		return false;
	}

	// Else had to succeed
	return true;
}

void Lock::Release()
{
	ReleaseMutex(m_Handle);
}

#elif defined(OS_LINUX) || defined(OS_OSX)

Lock::Lock()
{
	int result = pthread_mutex_init(&m_Lock, NULL);

	if (result != 0)
	{
		// TODO Do something -- I should have proper platform separation & construct with an instance
	}
}

Lock::~Lock()
{
	pthread_mutex_destroy(&m_Lock);
}

bool Lock::Acquire()
{
	pthread_mutex_lock(&m_Lock);

	// TODO: FAilure?

	return true;
}

void Lock::Release()
{
	pthread_mutex_unlock(&m_Lock);
}

#endif