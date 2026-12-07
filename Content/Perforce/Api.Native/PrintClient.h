#pragma once

#include <clientapi.h>
#include <string.h>

#include "TransientFileSys.h"
#include "Core.h"

// Represents P4 'client' object for file printing

class PrintClientUser : public ClientUser
{
private:
	T_ModuleApi_ContentCallback m_HandleContent;

	bool m_ErrorsSeen = false;
	bool m_WarningsSeen = false;

	TRAW_STRING_PTR m_DepotPath;
	TRAW_STRING_PTR m_Tag;

public:
	GlobalContext& m_GlobalContext;

	bool m_Verbose = false;
	
public:
	PrintClientUser(T_ModuleApi_ContentCallback handleContent, GlobalContext& context, TRAW_STRING_PTR depotPath, TRAW_STRING_PTR tag, bool verbose = false) :
		m_DepotPath(depotPath),
		m_Tag(tag),
		m_GlobalContext(context),
		//m_Verbose(true),
		m_Verbose(verbose)
	{
		m_HandleContent = handleContent;
	}

	GlobalContext& GetGlobalContext()
	{
		return m_GlobalContext;
	}

	bool HasErrors()
	{
		return m_ErrorsSeen;
	}

	bool HasWarnings()
	{
		return m_WarningsSeen;
	}

	virtual ~PrintClientUser() override
	{
	}

	virtual FileSys* File(FileSysType type) override;

	virtual void Message(Error* err) override
	{
		if (err != nullptr)
		{
			if (m_Verbose)
			{
				StrBuf buffer;

				err->Fmt(&buffer);
				m_GlobalContext.Log(LogLevel::Warning, "%s", buffer.Value());
			}

			switch (err->GetSeverity())
			{
			case E_FATAL:
			case E_FAILED:
			{
				StrBuf buffer;

				err->Fmt(&buffer);
				m_ErrorsSeen = true;
				m_GlobalContext.Log(LogLevel::Error, "%s", buffer.Value());

				break;
			}

			case E_WARN:
			{
				StrBuf buffer;

				err->Fmt(&buffer);
				m_WarningsSeen = true;
				m_GlobalContext.Log(LogLevel::Warning, "%s", buffer.Value());

				break;
			}

			default:
				// TODO Do anything?
				break;
			}
		}

		ClientUser::Message(err);
	}
	
	virtual void	OutputInfo(char level, const char* data) override
	{
		if (m_Verbose)
		{
			m_GlobalContext.Log(LogLevel::Warning, "OutputInfo...");
		}

		ClientUser::OutputInfo(level, data);
	}
	
	virtual void 	OutputBinary(const char* data, int length) override
	{
		if (m_Verbose)
		{
			m_GlobalContext.Log(LogLevel::Warning, "OutputBinary: %d bytes", length);
		}

		// TODO? Take this over and grab the data here instead of "custom file system?

		ClientUser::OutputBinary(data, length);
	}

	virtual void 	OutputText(const char* data, int length) override
	{
		if (m_Verbose)
		{
			m_GlobalContext.Log(LogLevel::Warning, "OutputText: %d bytes", length);
		}

		ClientUser::OutputText(data, length);
	}


	virtual void OutputError(const char* errBuf) override
	{
		// ClientUser::OutputError(errBuf);
		if (strstr(errBuf, " corrupted during transfer") != nullptr)
		{
			// Ignore
			// TODO Make the target string more accurate - should include the path properly
			return;
		}

		m_ErrorsSeen = true;
		m_GlobalContext.Log(LogLevel::Error, "%s", errBuf);
	}
};

class PrintToFileClientUser : public ClientUser
{
private:
	bool m_ErrorsSeen = false;
	bool m_WarningsSeen = false;

	TRAW_STRING_PTR m_DepotPath;

public:
	GlobalContext& m_GlobalContext;

	bool m_Verbose = false;

public:
	PrintToFileClientUser(GlobalContext& context, TRAW_STRING_PTR depotPath, bool verbose = false) :
		m_DepotPath(depotPath),
		m_GlobalContext(context),
		//m_Verbose(true),
		m_Verbose(verbose)
	{
	}

	virtual FileSys* File(FileSysType type) override;

	GlobalContext& GetGlobalContext()
	{
		return m_GlobalContext;
	}

	bool HasErrors()
	{
		return m_ErrorsSeen;
	}

	bool HasWarnings()
	{
		return m_WarningsSeen;
	}

	virtual ~PrintToFileClientUser() override
	{
	}

	virtual void OutputError(const char* errBuf) override
	{
		// ClientUser::OutputError(errBuf);

		m_ErrorsSeen = true;
		m_GlobalContext.Log(LogLevel::Error, "%s", errBuf);
	}

	virtual void Message(Error* err) override
	{
		if (err != nullptr)
		{
			if (m_Verbose)
			{
				StrBuf buffer;

				err->Fmt(&buffer);
				m_GlobalContext.Log(LogLevel::Warning, "%s", buffer.Value());
			}

			switch (err->GetSeverity())
			{
			case E_FATAL:
			case E_FAILED:
			{
				StrBuf buffer;

				err->Fmt(&buffer);
				m_ErrorsSeen = true;
				m_GlobalContext.Log(LogLevel::Error, "%s", buffer.Value());

				break;
			}

			case E_WARN:
			{
				StrBuf buffer;

				err->Fmt(&buffer);
				m_WarningsSeen = true;
				m_GlobalContext.Log(LogLevel::Warning, "%s", buffer.Value());

				break;
			}

			default:
				// TODO Do anything?
				break;
			}
		}

		ClientUser::Message(err);
	}

	virtual void	OutputInfo(char level, const char* data) override
	{
		if (m_Verbose)
		{
			m_GlobalContext.Log(LogLevel::Warning, "OutputInfo...");
		}

		ClientUser::OutputInfo(level, data);
	}

	virtual void 	OutputBinary(const char* data, int length) override
	{
		if (m_Verbose)
		{
			m_GlobalContext.Log(LogLevel::Warning, "OutputBinary: %d bytes", length);
		}

		// TODO? Take this over and grab the data here instead of "custom file system?

		ClientUser::OutputBinary(data, length);
	}

	virtual void 	OutputText(const char* data, int length) override
	{
		if (m_Verbose)
		{
			m_GlobalContext.Log(LogLevel::Warning, "OutputText: %d bytes", length);
		}

		ClientUser::OutputText(data, length);
	}
};

class ChangesClientUser_Old : public ClientUser
{
private:
	T_ModuleApi_StandardOutputCallback m_HandleContent;

public:
	bool m_ErrorsSeen = false;
	bool m_ParseResult = false;
	bool m_ParsedAnything = false;
	unsigned int m_LastChangelist = 0;

	ChangesClientUser_Old(T_ModuleApi_StandardOutputCallback handleContent)
	{
		m_HandleContent = handleContent;
	}

	virtual ~ChangesClientUser_Old() override
	{

	}

	virtual void 	Message(Error* err) override
	{
		ClientUser::Message(err);
	}

	virtual void 	OutputError(const char* errBuf) override
	{
		m_ErrorsSeen = true;

		// TODO: Error handling/logging!
		ClientUser::OutputError(errBuf);
	}

	virtual void	OutputInfo(char, const char* data) override
	{
		// ClientUser::OutputInfo(level, data);

		m_ParsedAnything = true;

		unsigned int revision;
		ApiResult res = m_HandleContent((TRAW_STRING_PTR)data, &revision);

		if (res == ApiResult::Success)
		{
			m_LastChangelist = revision;
			m_ParseResult = true;
		}
	}

	virtual void 	OutputText(const char* data, int length) override
	{
		ClientUser::OutputText(data, length);
	}
};

class ChangesClientUser : public ClientUser
{
public:
	bool m_ErrorsSeen = false;
	bool m_ParsedAnything = false;
	unsigned int m_LastChangelist = 0;

	virtual ~ChangesClientUser() override
	{
	}

	virtual void OutputStat(StrDict* dict) override
	{
		StrRef varName("change");
		StrPtr* var = dict->GetVar(varName);

		if (var != nullptr)
		{
			m_LastChangelist = var->Atoi();
			m_ParsedAnything = true;
		}
	}

	virtual void OutputError(const char* errBuf) override
	{
		m_ErrorsSeen = true;

		// TODO: Error handling/logging!
		ClientUser::OutputError(errBuf);
	}
};

class InputClientUser : public ClientUser
{
public:
	bool m_ParseResult = false;
	bool m_ParsedAnything = false;

	StrBuf m_Content;

	InputClientUser(char const* const content) :
		m_Content(content)
	{
	}

	virtual ~InputClientUser() override
	{
	}

	virtual void Message(Error* err) override
	{
		ClientUser::Message(err);
	}

	virtual void InputData(StrBuf* buf, Error* err) override
	{
		if (buf != nullptr)
		{
			buf->Set(m_Content);
		}

		if (err != nullptr)
		{
			err->Clear();
		}
	}

	bool m_ErrorsSeen = false;

	virtual void 	OutputError(const char* errBuf) override
	{
		// `//ue/ops/Engine/Binaries/*@10 - no such file(s).`

		if (strstr(errBuf, " - no such file(s).") != nullptr)
		{
			// Ignore
			// TODO Make the target string more accurate - should include the path properly
			return;
		}

		if (strstr(errBuf, " - no file(s) at that changelist number.") != nullptr)
		{
			// Ignore
			// TODO Make the target string more accurate - should include the path properly
			return;
		}

		// TODO: Interpret "Your session has expired, please login again." for more accurate error.

		m_ErrorsSeen = true;

		// TODO: Forward the error to trace
		ClientUser::OutputError(errBuf);
	}

	virtual void	OutputInfo(char, const char* /*data*/) override
	{
		// This forwards the information to stdout which is not desirable in my use case -> swallow it here.
		// ClientUser::OutputInfo(level, data);

		m_ParsedAnything = true;
	}

	virtual void 	OutputText(const char* data, int length) override
	{
		ClientUser::OutputText(data, length);
	}
};