#pragma once

#include <clientapi.h>
#include <string.h>

#include "TransientFileSys.h"
#include "Core.h"

class ContentClientUser : public ClientUser
{
protected:
	T_ModuleApi_Standard1OutputCallback m_HandleContent;
	FileRecordBuilder* m_Builder = nullptr;

	ILogger& m_Logger;

public:
	bool m_ParseResult = false;
	bool m_ParsedAnything = false;
	unsigned int m_LastChangelist = 0;

	ContentClientUser(T_ModuleApi_Standard1OutputCallback handleContent, FileRecordBuilder* builder, ILogger &logger):
		m_Logger(logger)
	{
		m_HandleContent = handleContent;
		m_Builder = builder;
	}

	virtual ~ContentClientUser() override
	{
	}

	// I override dedicated methods so don't want to override this one as well
	/*virtual void 	Message(Error* err) override
	{
		ClientUser::Message(err);
	}*/

	bool m_ErrorsSeen = false;

	virtual void 	OutputError(const char* errBuf) override
	{
		// `//test/stream/*@10 - no such file(s).`

		if (strstr(errBuf, " - no such file(s).") != nullptr)
		{
			// Ignore
			// TODO Make the target string more accurate - should include the path properly
			m_Logger.Log(LogLevel::Verbose, "%s (not treating as error)", errBuf);

			return;
		}

		if (strstr(errBuf, " - no file(s) at that changelist number.") != nullptr)
		{
			// Ignore
			// TODO Make the target string more accurate - should include the path properly
			m_Logger.Log(LogLevel::Verbose, "%s (not treating as error)", errBuf);

			return;
		}

		if (strstr(errBuf, " - file(s) up-to-date.") != nullptr)
		{
			// Ignore
			// TODO Make the target string more accurate - should include the path properly
			m_Logger.Log(LogLevel::Verbose, "%s (not treating as error)", errBuf);

			return;
		}

		// TODO: Interpret "Your session has expired, please login again." for more accurate error.

		m_ErrorsSeen = true;
		m_Logger.Log(LogLevel::Error, "P4 invocation: %s", errBuf);
	}

	virtual void	OutputInfo(char, const char* data) override
	{
		// This forwards the information to stdout which is not desirable in my use case -> swallow it here.
		// ClientUser::OutputInfo(level, data);

		m_ParsedAnything = true;

		if (m_HandleContent != nullptr)
		{
			m_HandleContent((TRAW_STRING_PTR)data);
		}

		if (m_Builder != nullptr)
		{
			m_Builder->Parse((TRAW_STRING_PTR)data);
		}
	}

	virtual void OutputStat(StrDict* dict) override
	{
		if ((m_Builder == nullptr) || (m_Builder->HandlesStat() == false))
		{
			ClientUser::OutputStat(dict);
		}
		else
		{
			m_Builder->HandleStat(dict);
		}
	}

	virtual void 	OutputText(const char* data, int length) override
	{
		ClientUser::OutputText(data, length);

		// m_Logger.Log(LogLevel::Error, "P4 invocation: %s");
	}
};

class WorkspaceDirContentClientUser : public ContentClientUser
{
public:
	WorkspaceDirContentClientUser(T_ModuleApi_Standard1OutputCallback handleContent, ILogger& logger) :
		ContentClientUser(handleContent, nullptr, logger)
	{
	}

	virtual ~WorkspaceDirContentClientUser() override
	{
	}

	virtual void OutputStat(StrDict* dict) override
	{
		StrRef pathArgName("streamDir");
		StrPtr* pathVar = dict->GetVar(pathArgName);

		if (pathVar != nullptr)
		{
			if (m_HandleContent != nullptr)
			{
				m_HandleContent((TRAW_STRING_PTR)pathVar->Value());
			}
		}
	}
};
