#pragma once

#include "Platform.h"
#include "TimeOutHandlingMode.h"

#include <clientapi.h>
#include <cassert>
#include <chrono>
#include <atomic>
#include <string>

template<typename TPayloadType> class CircularLinkListNode final
{
private:
	CircularLinkListNode<TPayloadType>* m_Next = this;
	CircularLinkListNode<TPayloadType>* m_Previous = this;

	TPayloadType m_Payload;

public:
	CircularLinkListNode(TPayloadType payload):
		m_Payload(payload)
	{
	}

	~CircularLinkListNode()
	{
		assert(m_Previous == this);
		assert(m_Next == this);
	}

	CircularLinkListNode<TPayloadType>* Next()
	{
		return m_Next;
	}

	void LinkAfter(CircularLinkListNode<TPayloadType>& node)
	{
		assert(m_Previous == this);
		assert(m_Next == this);

		m_Next = node.m_Next;
		m_Previous = &node;

		m_Next->m_Previous = this;
		m_Previous->m_Next = this;
	}

	CircularLinkListNode<TPayloadType>* UnlinkNext()
	{
		if (IsEmpty())
		{
			return nullptr;
		}

		auto next = m_Next;

		m_Next->Unlink();

		return next;
	}

	void Unlink()
	{
		m_Previous->m_Next = m_Next;
		m_Next->m_Previous = m_Previous;

		m_Next = this;
		m_Previous = this;
	}

	TPayloadType Payload() const
	{
		return m_Payload;
	}
	bool IsEmpty() const
	{
		return (m_Next == this);
	}
};

enum class ConnectionContentMode
{
	Standard,
	Tagged,
};

enum class LogLevel : unsigned int
{
	Debug = 0,
	Verbose = 1,
	Info = 2,
	Warning = 3,
	Error = 4,
	Fatal = 5,
};

class ILogger
{
public:
	virtual void Log(LogLevel level, const char* format, ...) = 0;
};

class Connection: public KeepAlive
{
private:
	ClientApi m_ServerApi;
	CircularLinkListNode<Connection*> m_ChainNode;
	ConnectionContentMode m_Mode = ConnectionContentMode::Standard;

	// Time of the most recent state change (acq/release)
	std::atomic<std::chrono::system_clock::time_point> m_Timestamp;

	enum class State
	{
		InUse,
		Idle,
	};

	State m_State = State::Idle;

	std::atomic<T_ModuleApi_IsCancelledCallback> m_IsCancelledCallback = nullptr;
	std::atomic<bool> m_TimedOut = false;
	std::atomic<bool> m_TimeOutWarningEmitted = false;
	std::atomic<bool> m_Cancelled = false;
	ILogger& m_Logger;

	std::string m_Server;
	std::string m_User;
	std::string m_Tickets;
	std::string m_TrustFile;

public:
	std::string const& GetServer() const { return m_Server; }
	std::string const& GetUser() const { return m_User; }
	std::string const& GetTickets() const { return m_Tickets; }
	std::string const& GetTrustFile() const { return m_TrustFile; }
	ConnectionContentMode GetContentMode() const { return m_Mode; }

	ILogger& GetLogger() const { return m_Logger; }

public:
	Connection(ILogger& logger, ConnectionContentMode mode);

	ClientApi& ServerApi()
	{
		return m_ServerApi;
	}

	bool Init(TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, Error &error)
	{
		if (server == nullptr)
		{
			m_Logger.Log(LogLevel::Error, "Server not defined");
			error.Set(E_FAILED, "Server not defined");

			return false;
		}

		if (user == nullptr)
		{
			m_Logger.Log(LogLevel::Error, "User not defined");
			error.Set(E_FAILED, "User not defined");

			return false;
		}

		m_Server = server;
		m_User = user;

		m_ServerApi.DefinePort(server, &error);
		m_ServerApi.DefineUser(user, &error);

		if (tickets != nullptr)
		{
			m_Tickets = tickets;
	
			m_ServerApi.SetTicketFile(tickets);
		}

		if (trustFile != nullptr)
		{
			m_TrustFile = trustFile;

			m_ServerApi.SetTrustFile(trustFile);
		}

		m_ServerApi.Init(&error);

		// TODO Check error status after each invocation?

		return (m_ServerApi.GetErrors() == 0);
	}

	~Connection();

	void Unlink()
	{
		m_ChainNode.Unlink();
	}

	void LinkAfter(CircularLinkListNode<Connection *>& node)
	{
		m_ChainNode.LinkAfter(node);
	}

	void Reset()
	{
		//m_ServerApi.
		m_TimedOut = 0;
		m_TimeOutWarningEmitted = false;
		m_Cancelled = 0;
		m_IsCancelledCallback = nullptr;
	}

	void OnAcquired(unsigned long long timestamp);
	void OnReleased(unsigned long long timestamp);
	void OnTicked(const std::chrono::system_clock::duration& softTimeOut, const std::chrono::system_clock::duration& hardTimeOut);

	void BindCancellationCallback(T_ModuleApi_IsCancelledCallback cancellationCallback);

	// KeepAlive implementation
public:
	virtual int	IsAlive();
	virtual void Clear();
	virtual int	PollMs();

	bool IsAborted();
};