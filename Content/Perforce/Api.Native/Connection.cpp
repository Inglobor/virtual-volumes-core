#include "Connection.h"

#include <chrono>
#include <atomic>

// TODO: Replace this with actual _stats_
std::atomic<int> s_DbgConnectionCounter { 0 };

Connection::Connection(ILogger& logger, ConnectionContentMode mode) :
	m_ChainNode(this),
	m_Mode(mode),
	m_TimedOut(false),
	m_TimeOutWarningEmitted(false),
	m_Logger(logger)
{
	m_Timestamp = std::chrono::system_clock::now();

	s_DbgConnectionCounter++;
}

void Connection::OnAcquired(unsigned long long /*timestamp*/)
{
	m_Timestamp = std::chrono::system_clock::now();
	m_State = State::InUse;

	// Clear the keep-alive
	Clear();
}

Connection::~Connection()
{
	Error error;

	m_ServerApi.Final(&error);
	s_DbgConnectionCounter--;

	m_Logger.Log(LogLevel::Verbose, "Destroyed connection '%p'. Pending connections: %d", this, (int) s_DbgConnectionCounter);
}
