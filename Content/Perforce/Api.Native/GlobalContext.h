#pragma once

#include "Platform.h"

#include "Core.h"
#include "Connection.h"

typedef CircularLinkListNode<Connection*> TConnectionListNode, *TConnectionListNodePtr;

class ConnectionCache
{
private:
	Lock m_Lock;

	TConnectionListNode m_IdleConnectionsAnchor;
	TConnectionListNode m_InUseConnectionsAnchor;

	unsigned long long m_TickTimeStamp = 0;

	std::chrono::system_clock::duration m_InUseSoftTimeOut = std::chrono::system_clock::duration(ULLONG_MAX);
	std::chrono::system_clock::duration m_InUseHardTimeOut = std::chrono::system_clock::duration(ULLONG_MAX);
	std::chrono::system_clock::duration m_IdleSoftTimeOut = std::chrono::system_clock::duration(ULLONG_MAX);
	std::chrono::system_clock::duration m_IdleHardTimeOut = std::chrono::system_clock::duration(ULLONG_MAX);

	ILogger* m_Logger;
	ConnectionContentMode m_Mode;

public:
	ConnectionCache(ILogger *logger, ConnectionContentMode mode);
	virtual ~ConnectionCache();

	bool Tick(unsigned long long timestamp);
	bool ConfigureTimeoutBehavior(TimeOutConfiguration& timeOutConfiguration);

	Connection* AcquireConnection(TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, bool forceNew = false);
	bool ReleaseConnection(Connection* instance, bool cache = true);
};

class GlobalContext : public ILogger
{
private:
	ConnectionCache m_StandardConnections;
	ConnectionCache m_TaggedConnections;

	unsigned long long m_TickTimeStamp = 0;

	std::chrono::system_clock::duration m_InUseSoftTimeOut = std::chrono::system_clock::duration(ULLONG_MAX);
	std::chrono::system_clock::duration m_InUseHardTimeOut = std::chrono::system_clock::duration(ULLONG_MAX);
	std::chrono::system_clock::duration m_IdleSoftTimeOut = std::chrono::system_clock::duration(ULLONG_MAX);
	std::chrono::system_clock::duration m_IdleHardTimeOut = std::chrono::system_clock::duration(ULLONG_MAX);

public:
	GlobalContext();
	virtual ~GlobalContext();

	void Init(T_ModuleApi_TraceCallback traceCallback);
	void Finalize();

	void Log(TRAW_STRING_PTR message, LogLevel severity);
	virtual void Log(LogLevel level, const char* format, ...) override;

	bool Tick(unsigned long long timestamp);
	bool ConfigureTimeoutBehavior(TimeOutConfiguration& timeOutConfiguration);

	Connection* AcquireConnection(TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, ConnectionContentMode mode, bool forceNew = false);
	bool ReleaseConnection(Connection* instance, bool cache = true);

private:
	T_ModuleApi_TraceCallback m_TraceCallback = nullptr;
};

GlobalContext* CreateContext();
void DestroyContext(THANDLE_TYPE handle);
GlobalContext* GetContext(THANDLE_TYPE handle);
