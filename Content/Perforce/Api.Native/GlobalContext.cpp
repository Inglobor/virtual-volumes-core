#include "GlobalContext.h"

#include <stdarg.h>
#include <atomic>
#include <chrono>

GlobalContext g_GlobalContext;

GlobalContext& GetContext()
{
	return g_GlobalContext;
}

GlobalContext* CreateContext()
{
	return new GlobalContext();
}

void DestroyContext(THANDLE_TYPE handle)
{
	GlobalContext *context = (GlobalContext *) handle;

	if (context != nullptr)
	{
		delete context;
	}
}

GlobalContext* GetContext(THANDLE_TYPE handle)
{
	return (GlobalContext *) handle;
}

GlobalContext::GlobalContext():
	m_StandardConnections(this, ConnectionContentMode::Standard),
	m_TaggedConnections(this, ConnectionContentMode::Tagged)
{
}

GlobalContext::~GlobalContext()
{
	Log(LogLevel::Verbose, "P4 Api.Native: Destroying Context instance");
	Log(LogLevel::Debug, "P4 Api.Native: Destroying Context instance: %p", this);
}

void GlobalContext::Init(T_ModuleApi_TraceCallback traceCallback)
{
	m_TraceCallback = traceCallback;

	Log(LogLevel::Verbose, "P4 Api.Native: Initializing Context instance");
	Log(LogLevel::Debug, "P4 Api.Native: Initializing Context instance: %p; %llu (%lx)", this, (unsigned long long) __cplusplus, __cplusplus);
}

void GlobalContext::Finalize()
{
	m_TraceCallback = nullptr;
}

void GlobalContext::Log(TRAW_STRING_PTR message, LogLevel severity)
{
	if (m_TraceCallback != nullptr)
	{
		m_TraceCallback(message, (unsigned int)severity);
	}
}

void GlobalContext::Log(LogLevel level, const char* format, ...)
{
	char buf1[1024];

	va_list args;

	va_start(args, format);		// The `format` here is wrong

	vsnprintf(buf1, 1024, format, args);
	Log(buf1, level);

	va_end(args);
}

extern std::atomic<int> s_DbgConnectionCounter;

bool GlobalContext::Tick(unsigned long long timestampInTicks)
{
	if (s_DbgConnectionCounter > 0)
	{
		this->Log(LogLevel::Verbose, "P4 Api.Native: there are %d live (in-use and idle) connections", (int)s_DbgConnectionCounter);
	}

	m_StandardConnections.Tick(timestampInTicks);
	m_TaggedConnections.Tick(timestampInTicks);
	
	return true;
}

bool GlobalContext::ConfigureTimeoutBehavior(TimeOutConfiguration& timeOutConfiguration)
{
	m_StandardConnections.ConfigureTimeoutBehavior(timeOutConfiguration);
	m_TaggedConnections.ConfigureTimeoutBehavior(timeOutConfiguration);

	return true;
}

Connection* GlobalContext::AcquireConnection(TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, ConnectionContentMode mode, bool forceNew)
{
	switch (mode)
	{
	case ConnectionContentMode::Standard:
		return m_StandardConnections.AcquireConnection(server, user, tickets, trustFile, forceNew);
	case ConnectionContentMode::Tagged:
		return m_TaggedConnections.AcquireConnection(server, user, tickets, trustFile, forceNew);
	default:
		Log(LogLevel::Error, (TRAW_STRING_PTR)"P4 Api.Native: Unsupported connection content mode: %x", mode);

		return nullptr;
	}
}

bool GlobalContext::ReleaseConnection(Connection* instance, bool cache)
{
	switch (instance->GetContentMode())
	{
	case ConnectionContentMode::Standard:
		return m_StandardConnections.ReleaseConnection(instance, cache);
	case ConnectionContentMode::Tagged:
		return m_TaggedConnections.ReleaseConnection(instance, cache);
	default:
		Log(LogLevel::Error, (TRAW_STRING_PTR)"P4 Api.Native: Unsupported connection content mode: %x", instance->GetContentMode());

		return false;
	}
}

ConnectionCache::ConnectionCache(ILogger* logger, ConnectionContentMode mode) :
	m_IdleConnectionsAnchor(nullptr),
	m_InUseConnectionsAnchor(nullptr),
	m_Logger(logger),
	m_Mode(mode)
{
}

ConnectionCache::~ConnectionCache()
{
	while (m_IdleConnectionsAnchor.IsEmpty() == false)
	{
		TConnectionListNodePtr current = m_IdleConnectionsAnchor.Next();

		current->Unlink();
		delete current->Payload();

		m_Logger->Log(LogLevel::Verbose, "P4 Api.Native: Destroying Connection instance (3)");
		m_Logger->Log(LogLevel::Debug, "P4 Api.Native: Destroying Connection instance (3): %p", current);
	}

	m_Logger->Log(LogLevel::Verbose, "P4 Api.Native: Destroying Cache instance");
	m_Logger->Log(LogLevel::Debug, "P4 Api.Native: Destroying Cache instance: %p", this);
}

bool ConnectionCache::Tick(unsigned long long timestampInTicks)
{
	unsigned long long currentTicks = InterlockedExchange(&m_TickTimeStamp, timestampInTicks);

	UNUSED_VARIABLE(currentTicks);

	// Wrap current if need be
	if (m_Lock.Acquire() == false)
	{
		return false;
	}

	TConnectionListNodePtr inUse = m_InUseConnectionsAnchor.Next();

	while (inUse != &m_InUseConnectionsAnchor)
	{
		inUse->Payload()->OnTicked(m_InUseSoftTimeOut, m_InUseHardTimeOut);
		inUse = inUse->Next();
	}

	TConnectionListNodePtr idle = m_IdleConnectionsAnchor.Next();

	while (idle != &m_IdleConnectionsAnchor)
	{
		Connection* current = idle->Payload();

		idle = idle->Next();
		current->OnTicked(m_IdleSoftTimeOut, m_IdleHardTimeOut);

		if (current->IsAborted())
		{
			current->Unlink();
			delete current;
		}
	}

	m_Lock.Release();

	return true;
}

bool ConnectionCache::ConfigureTimeoutBehavior(TimeOutConfiguration& timeOutConfiguration)
{
	m_IdleSoftTimeOut = std::chrono::seconds(timeOutConfiguration.m_IdleSoftTimeOut);
	m_IdleHardTimeOut = std::chrono::seconds(timeOutConfiguration.m_IdleHardTimeOut);
	m_InUseSoftTimeOut = std::chrono::seconds(timeOutConfiguration.m_InUseSoftTimeOut);
	m_InUseHardTimeOut = std::chrono::seconds(timeOutConfiguration.m_InUseHardTimeOut);

	return true;
}

Connection* ConnectionCache::AcquireConnection(TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, bool forceNew)
{
	m_Logger->Log(LogLevel::Verbose, (TRAW_STRING_PTR)"AcquireConnection: starting (mode: %s, new: %d)", m_Mode == ConnectionContentMode::Standard ? "standard" : "tagged", forceNew);

	if (forceNew == false)
	{
		if (m_Lock.Acquire() == false)
		{
			return nullptr;
		}

		TConnectionListNodePtr candidate = m_IdleConnectionsAnchor.Next();

		std::string saneTickets = tickets == nullptr ? "" : tickets;
		std::string saneTrustFile = trustFile == nullptr ? "" : trustFile;

		while (candidate != &m_IdleConnectionsAnchor)
		{
			if ((candidate->Payload()->GetServer() != server)
				|| (candidate->Payload()->GetUser() != user)
				|| (candidate->Payload()->GetTickets() != saneTickets)
				|| (candidate->Payload()->GetTrustFile() != saneTrustFile)
				)
			{
				candidate = candidate->Next();

				continue;
			}

			candidate->Unlink();
			candidate->LinkAfter(m_InUseConnectionsAnchor);
			candidate->Payload()->OnAcquired(m_TickTimeStamp);

			m_Lock.Release();

			return candidate->Payload();
		}

		m_Lock.Release();
	}

	m_Logger->Log(LogLevel::Verbose, (TRAW_STRING_PTR)"AcquireConnection: constructing new");

	Connection* instance = new Connection(*m_Logger, m_Mode);

	{
		m_Logger->Log(LogLevel::Debug, (TRAW_STRING_PTR)"P4 Api.Native: Constructing new connection instance: %p", instance);
	}

	if (m_Mode == ConnectionContentMode::Tagged)
	{
		instance->ServerApi().SetProtocol("tag", "");
	}

	Error p4error;

	bool initResult = instance->Init(server, user, tickets, trustFile, p4error);

	if ((initResult == false) || (p4error.IsError()))
	{
		StrBuf buf;

		p4error.StrError(buf);
		m_Logger->Log(LogLevel::Error, (TRAW_STRING_PTR) "AcquireConnection: failed to initialize connection (server '%s', user '%s', ticket file '%s', trust file '%s'). P4 error '%s'.", server, user, tickets, trustFile, buf.Text());

		delete instance;

		m_Logger->Log(LogLevel::Debug, "P4 Api.Native: Destroying Connection instance (1): %p", instance);

		return nullptr;
	}

	if (m_Lock.Acquire())
	{
		m_Logger->Log(LogLevel::Verbose, (TRAW_STRING_PTR)"AcquireConnection: lock acquired");

		instance->LinkAfter(m_InUseConnectionsAnchor);
		instance->OnAcquired(m_TickTimeStamp);

		m_Lock.Release();
	}

	return instance;
}

bool ConnectionCache::ReleaseConnection(Connection* instance, bool cache)
{
	if (m_Lock.Acquire() == false)
	{
		return false;
	}

	instance->OnReleased(m_TickTimeStamp);
	instance->Unlink();

	if (cache == false)
	{
		m_Lock.Release();

		delete instance;

		m_Logger->Log(LogLevel::Verbose, "P4 Api.Native: Destroying Connection instance (2)");
		m_Logger->Log(LogLevel::Debug, "P4 Api.Native: Destroying Connection instance (2): %p", instance);

		return true;
	}

	instance->Reset();
	instance->LinkAfter(m_IdleConnectionsAnchor);

	m_Lock.Release();

	return true;
}

int Connection::IsAlive()
{
	if (m_IsCancelledCallback != nullptr)
	{
		T_ModuleApi_IsCancelledCallback callback = m_IsCancelledCallback;

		if (callback() != 0)
		{
			m_Cancelled = true;

			return 0;
		}
	}

	if (m_TimedOut)
	{
		return 0;
	}

	return 1;
}

void Connection::Clear()
{
	KeepAlive::Clear();

	m_TimedOut = 0;
	m_TimeOutWarningEmitted = false;
}

int	Connection::PollMs()
{
	// TODO: Does P4 API check this once only, or is it getting requeried as we go?
	return 1000;
}

bool Connection::IsAborted()
{
	return m_TimedOut || m_Cancelled;
}

void Connection::OnReleased(unsigned long long /*timestamp*/)
{
	m_Timestamp = std::chrono::system_clock::now();
	m_State = State::Idle;

	m_IsCancelledCallback = nullptr;

	// Clear the keep-alive
	Clear();
}

void Connection::BindCancellationCallback(T_ModuleApi_IsCancelledCallback cancellationCallback)
{
	m_IsCancelledCallback = cancellationCallback;
}

void Connection::OnTicked(const std::chrono::system_clock::duration& softTimeout, const std::chrono::system_clock::duration& hardTimeout)
{
	std::chrono::system_clock::duration timeInState = std::chrono::system_clock::now() - m_Timestamp.load();

	if (timeInState > hardTimeout)
	{
		if (m_TimedOut == false)
		{
			m_Logger.Log(LogLevel::Info, "Context '%p' timed out (%s), aborting...", this, (m_State == State::InUse) ? "in use" : "idle");
			m_TimedOut = true;
		}
	}
	else if ((timeInState > softTimeout) && (m_TimeOutWarningEmitted == false))
	{
		m_Logger.Log(LogLevel::Info, "Context '%p' timed out (%s), reporting...", this, (m_State == State::InUse) ? "in use" : "idle");
		m_TimeOutWarningEmitted = true;
	}
}

