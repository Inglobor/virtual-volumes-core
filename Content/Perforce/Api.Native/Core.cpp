#include "Core.h"
#include "Connection.h"

#include <iostream>
#include <string>
#include <map>
#include <set>
#include "PrintClient.h"
#include "ContentClientUser.h"
#include "GlobalContext.h"

#include <debug.h>
#include <signaler.h>

extern Signaler signaler;

// TODO: Make this a requirement on Linux
#ifdef HAS_CPP17
	#pragma message("P4 has C++ 17 support")
#endif

#ifdef HAS_CPP20
	#pragma message("P4 has C++ 20 support")
#endif

class FileRecordBuilder;

ApiResult CreateStreamWorkspaceInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR /*server*/, TRAW_STRING_PTR /*user*/, TRAW_STRING_PTR /*tickets*/, TRAW_STRING_PTR streamName, TRAW_STRING_PTR workspaceName);
ApiResult CreateWorkspaceInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR /*server*/, TRAW_STRING_PTR /*user*/, TRAW_STRING_PTR /*tickets*/, TRAW_STRING_PTR depotPath, TRAW_STRING_PTR workspaceName);
ApiResult DestroyWorkspaceInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR /*server*/, TRAW_STRING_PTR user, TRAW_STRING_PTR /*tickets*/, TRAW_STRING_PTR workspaceName);
ApiResult GetWorkspaceSizesInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR /*server*/, TRAW_STRING_PTR user, TRAW_STRING_PTR /*tickets*/, TRAW_STRING_PTR workspaceName, int revision, FileRecordBuilder* handleNodeContentCallback);

ApiResult GetTreeContentInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR depotPath, bool isStream, int* targetChangelist, TRAW_STRING_PTR workspaceName, TRAW_STRING_PTR fieldSetString, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback, FileRecordBuilder* builder);
ApiResult GetStreamInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR streamPath, int revision, T_ModuleApi_StandardOutputCallback onBufferReadyInst);

ApiResult GetPathKeysInternal(GlobalContext& /*context*/, Connection& c, RequestScope scope, TRAW_STRING_PTR depotPath, int targetChangelist, FileRecordBuilder* handleNodeContentCallback);
ApiResult GetWorkspacePathKeysInternal(Connection& c, TRAW_STRING_PTR workspaceName, FileRecordBuilder *handleNodeContentCallback);
ApiResult GetShelveContentInternal(GlobalContext& context, Connection& c, int shelveNumber, TRAW_STRING_PTR fieldSetString, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback);

bool ToChangeType(char const* const data, ChangeType& change)
{
	if (strcmp(data, "edit") || strcmp(data, "integrate"))
	{
		change = ChangeType::Update;

		return true;
	}

	if (strcmp(data, "add") || strcmp(data, "branch") || strcmp(data, "move/add"))
	{
		change = ChangeType::Add;

		return true;
	}

	if (strcmp(data, "delete") || strcmp(data, "move/delete"))
	{
		change = ChangeType::Delete;

		return true;
	}

	change = ChangeType::Unknown;

	return false;
}

bool ToSizeInfoType(char const* const data, SizeInfoType& sizeType)
{
	if ((strstr(data, "text") == data) || (strstr(data, "utf") == data))
	{
		sizeType = SizeInfoType::Text;

		return true;
	}

	sizeType = SizeInfoType::Binary;

	return true;
}

bool ToSizeInfoType2(StrPtr &data, FileType::Flags& sizeType)
{
	// File types are as follows:
	// - types:
	//   - text
	//   - binary
	//   - symlink
	//   - apple
	//   - resource
	//   - unicode
	//   - utf16
	//   - utf8
	// Flags are optional and added after "+" sign which itself is only added if there are flags
	// - additive flags (workspace storage flags):
	//   - m (local mod times)
	//   - w (always writeable)
	//   - x (exec bit)
	//   - k or ko (exclusive - RCS keyword expansion)
	//   - l (exclusive checkout)
	// - storage flags (exclusive)
	//   - C (compress - binary default)
	//   - D (delta - text default)
	//   - F (full file)
	// - storage flags (additive)
	//   - S# (maximum number of revisions to store; 1-10 and powers of 2 up to 512)
	// - example:
	//   - text+FkolS7mwx

	if (data.StartsWith("text", 4) != 0)
	{
		sizeType = FileType::Text;
	}
	else if (data.StartsWith("binary", 6) != 0)
	{
		sizeType = FileType::Binary;
	}
	else if (data.StartsWith("symlink", 7) != 0)
	{
		sizeType = FileType::Symlink;
	}
	else if (data.StartsWith("apple", 5) != 0)
	{
		sizeType = FileType::Apple;
	}
	else if (data.StartsWith("resource", 8) != 0)
	{
		sizeType = FileType::Resource;
	}
	else if (data.StartsWith("unicode", 7) != 0)
	{
		sizeType = FileType::Unicode;
	}
	else if (data.StartsWith("utf8", 4) != 0)
	{
		sizeType = FileType::Utf8;
	}
	else if (data.StartsWith("utf16", 5) != 0)
	{
		sizeType = FileType::Utf16;
	}
	else
	{
		sizeType = FileType::Undefined;

		return false;
	}

	StrBuf separator("+");
	const char* separatorOffset = data.Contains(separator);

	if (separatorOffset != nullptr)
	{
		// Interpretation flags
		if (strstr(separatorOffset + 1, "m"))
		{
			sizeType = (FileType::Flags) (sizeType | FileType::LocalModTime);
		}

		if (strstr(separatorOffset + 1, "w"))
		{
			sizeType = (FileType::Flags)(sizeType | FileType::Writeable);
		}

		if (strstr(separatorOffset + 1, "x"))
		{
			sizeType = (FileType::Flags)(sizeType | FileType::Executable);
		}

		if (strstr(separatorOffset + 1, "l"))
		{
			sizeType = (FileType::Flags)(sizeType | FileType::Exclusive);
		}

		if (strstr(separatorOffset + 1, "ko"))
		{
			sizeType = (FileType::Flags)(sizeType | FileType::LimitedExpandRCSs);
		}
		else if (strstr(separatorOffset + 1, "k"))
		{
			sizeType = (FileType::Flags)(sizeType | FileType::ExpandRCSs);
		}

		// - storage flags (exclusive)
		//   - C (compress - binary default)
		//   - D (delta - text default)
		//   - F (full file)
		if (strstr(separatorOffset + 1, "C"))
		{
			sizeType = (FileType::Flags)(sizeType | FileType::Compress);
		}
		else if (strstr(separatorOffset + 1, "D"))
		{
			sizeType = (FileType::Flags)(sizeType | FileType::Delta);
		}
		else if (strstr(separatorOffset + 1, "F"))
		{
			sizeType = (FileType::Flags)(sizeType | FileType::Full);
		}

		// - storage flags (additive)
		//   - S# (maximum number of revisions to store; 1-10 and powers of 2 up to 512)

		// Not relevant/important at the moment
	}

	return true;
}

SizeInfoType FullFileTypeToSizeInfoType(FileType::Flags& type)
{
	if (((type & FileType::Text) != 0) || ((type & FileType::Utf8) != 0) || ((type & FileType::Utf16) != 0))
	{
		return SizeInfoType::Text;
	}

	return SizeInfoType::Binary;
}

class DepotFileRecordBuilder : public FileRecordBuilder
{
private:
	T_ModuleApi_DepotFileRecordCallback m_Callback;

	unsigned int m_DeletedFileFields = (unsigned int)FileFields::None;
	unsigned int m_ExitingFileFields = (unsigned int)FileFields::None;

	std::string m_DepotPathPrefix;

public:
	DepotFileRecordBuilder(TRAW_STRING_PTR depotPath, T_ModuleApi_DepotFileRecordCallback callback) :
		FileRecordBuilder(std::string())
	{
		m_Callback = callback;
		m_DepotPathPrefix = depotPath;

		m_DeletedFileFields = ((unsigned int)FileFields::DepotFile | (unsigned int)FileFields::HeadAction | (unsigned int)FileFields::HeadType | (unsigned int)FileFields::HeadRev | (unsigned int)FileFields::HeadChange | (unsigned int)FileFields::HeadTime | (unsigned int)FileFields::HeadModTime);
		m_ExitingFileFields = ((unsigned int)m_DeletedFileFields | (unsigned int)FileFields::FileSize);
	}

	virtual bool Parse(TRAW_STRING_PTR data) final override
	{
		bool result = FileRecordBuilder::Parse(data);

		if (result == false)
		{
			return result;
		}

		if ((m_FileFieldsSeen & m_ExitingFileFields) == m_ExitingFileFields)
		{
			m_Callback((TRAW_STRING_PTR)m_DepotFile.c_str() + m_DepotPathPrefix.length(), (unsigned int)m_ChangeType, (unsigned int)m_SizeType, m_Revision, m_Changelist, m_HeadTime, m_HeadModTime, m_Size);

			Reset();
		}
		else if (((m_FileFieldsSeen & m_DeletedFileFields) == m_DeletedFileFields) && (m_ChangeType == ChangeType::Delete))
		{
			m_Callback((TRAW_STRING_PTR)m_DepotFile.c_str() + m_DepotPathPrefix.length(), (unsigned int)m_ChangeType, (unsigned int)SizeInfoType::Binary, m_Revision, m_Changelist, m_HeadTime, m_HeadModTime, 0);

			Reset();
		}

		return true;
	}

private:
	StrRef m_DepotFileVarName = StrRef("depotFile");
	StrRef m_HeadActionVarName = StrRef("headAction");

	StrRef m_HeadTypeVarName = StrRef("headType");
	StrRef m_HeadRevVarName = StrRef("headRev");
	StrRef m_HeadChangeVarName = StrRef("headChange");

	StrRef m_HeadTimeVarName = StrRef("headTime");
	StrRef m_HeadModTimeVarName = StrRef("headModTime");
	StrRef m_FileSizeVarName = StrRef("fileSize");

public:
	virtual bool HandlesStat() override
	{
		return true;
	}

	virtual void HandleStat(StrDict* dict) override
	{
		StrPtr* depotFileVar = dict->GetVar(m_DepotFileVarName);
		StrPtr* headActionVar = dict->GetVar(m_HeadActionVarName);
		StrPtr* headTypeVar = dict->GetVar(m_HeadTypeVarName);
		StrPtr* headRevVar = dict->GetVar(m_HeadRevVarName);
		StrPtr* headChangeVar = dict->GetVar(m_HeadChangeVarName);
		StrPtr* headTimeVar = dict->GetVar(m_HeadTimeVarName);
		StrPtr* headModTimeVar = dict->GetVar(m_HeadModTimeVarName);
		StrPtr* fileSizeVar = dict->GetVar(m_FileSizeVarName);

		if ((depotFileVar == nullptr) || (headActionVar == nullptr) || (headTypeVar == nullptr)
			|| (headRevVar == nullptr) || (headChangeVar == nullptr) || (headTimeVar == nullptr) || (headModTimeVar == nullptr))
		{
			// TODO: Log this?
			return;
		}

		ChangeType changeType;

		if (ToChangeType((TRAW_STRING_PTR)headActionVar->Value(), changeType) == false)
		{
			return;
		}

		unsigned int revision = headRevVar->Atoi();
		unsigned int changelist = headChangeVar->Atoi();
		unsigned long long headTime = headTimeVar->Atoi64();
		unsigned long long headModTime = headModTimeVar->Atoi64();

		//if ((headRevVar->Atoi(&revision) == false) || (headChangeVar->Atoi(&changelist) == false)
		//	|| (headTimeVar->Atoi64(&headTime) == false) || (headModTimeVar->Atoi64(&headModTime) == false))
		//{
		//	return;
		//}

		if (changeType == ChangeType::Delete)
		{
			m_Callback((TRAW_STRING_PTR)depotFileVar->Value() + m_DepotPathPrefix.length(), (unsigned int)changeType, (unsigned int)SizeInfoType::Binary, revision, changelist, headTime, headModTime, 0);
		}
		else
		{
			if (fileSizeVar == nullptr)
			{
				// TODO: Log this?
				return;
			}

			unsigned long long size = fileSizeVar->Atoi64();
			FileType::Flags type;

			if (ToSizeInfoType2(*headTypeVar, type) == false)
			{
				// TODO: Log this
				// GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

				return;
			}

			m_Callback((TRAW_STRING_PTR)depotFileVar->Value() + m_DepotPathPrefix.length(), (unsigned int)changeType, (unsigned int)type, revision, changelist, headTime, headModTime, size);
		}
	}
};

class StreamFileRecordBuilder : public FileRecordBuilder
{
private:
	T_ModuleApi_StreamFileRecordCallback m_Callback;

	unsigned int m_DeletedFileFields = (unsigned int)FileFields::None;
	unsigned int m_ExitingFileFields = (unsigned int)FileFields::None;

	std::string m_DepotPathPrefix;

public:
	StreamFileRecordBuilder(TRAW_STRING_PTR depotPath, T_ModuleApi_StreamFileRecordCallback callback) :
		FileRecordBuilder(std::string())
	{
		m_Callback = callback;
		m_DepotPathPrefix = depotPath;

		m_DeletedFileFields = ((unsigned int)FileFields::StreamFile | (unsigned int)FileFields::DepotFile | (unsigned int)FileFields::HeadAction | (unsigned int)FileFields::HeadType | (unsigned int)FileFields::HeadRev | (unsigned int)FileFields::HeadChange | (unsigned int)FileFields::HeadTime | (unsigned int)FileFields::HeadModTime);
		m_ExitingFileFields = ((unsigned int)m_DeletedFileFields | (unsigned int)FileFields::FileSize);
	}

	virtual bool Parse(TRAW_STRING_PTR data) final override
	{
		UNUSED_VARIABLE(data);

		assert(false && "This is not expected anymore!");

		//bool result = FileRecordBuilder::Parse(data);

		//if (result == false)
		//{
		//	return result;
		//}

		//if ((m_FileFieldsSeen & m_ExitingFileFields) == m_ExitingFileFields)
		//{
		//	m_Callback((TRAW_STRING_PTR)m_DepotFile.c_str() + m_DepotPathPrefix.length(), (unsigned int)m_ChangeType, (unsigned int)m_SizeType, m_Revision, m_Changelist, m_HeadTime, m_HeadModTime, m_Size);

		//	Reset();
		//}
		//else if (((m_FileFieldsSeen & m_DeletedFileFields) == m_DeletedFileFields) && (m_ChangeType == ChangeType::Delete))
		//{
		//	m_Callback((TRAW_STRING_PTR)m_DepotFile.c_str() + m_DepotPathPrefix.length(), (unsigned int)m_ChangeType, (unsigned int)SizeInfoType::Binary, m_Revision, m_Changelist, m_HeadTime, m_HeadModTime, 0);

		//	Reset();
		//}

		return true;
	}

private:
	StrRef m_DepotFileVarName = StrRef("depotFile");
	StrRef m_StreamFileVarName = StrRef("streamFile");
	StrRef m_HeadActionVarName = StrRef("headAction");

	StrRef m_HeadTypeVarName = StrRef("headType");
	StrRef m_HeadRevVarName = StrRef("headRev");
	StrRef m_HeadChangeVarName = StrRef("headChange");

	StrRef m_HeadTimeVarName = StrRef("headTime");
	StrRef m_HeadModTimeVarName = StrRef("headModTime");
	StrRef m_FileSizeVarName = StrRef("fileSize");

public:
	virtual bool HandlesStat() override
	{
		return true;
	}

	virtual void HandleStat(StrDict* dict) override
	{
		StrPtr* depotFileVar = dict->GetVar(m_DepotFileVarName);
		StrPtr* streamFileVar = dict->GetVar(m_StreamFileVarName);
		StrPtr* headActionVar = dict->GetVar(m_HeadActionVarName);
		StrPtr* headTypeVar = dict->GetVar(m_HeadTypeVarName);
		StrPtr* headRevVar = dict->GetVar(m_HeadRevVarName);
		StrPtr* headChangeVar = dict->GetVar(m_HeadChangeVarName);
		StrPtr* headTimeVar = dict->GetVar(m_HeadTimeVarName);
		StrPtr* headModTimeVar = dict->GetVar(m_HeadModTimeVarName);
		StrPtr* fileSizeVar = dict->GetVar(m_FileSizeVarName);

		if ((streamFileVar == nullptr) || (depotFileVar == nullptr) || (headActionVar == nullptr) || (headTypeVar == nullptr)
			|| (headRevVar == nullptr) || (headChangeVar == nullptr) || (headTimeVar == nullptr) || (headModTimeVar == nullptr))
		{
			// TODO: Log this?
			return;
		}

		ChangeType changeType;

		if (ToChangeType((TRAW_STRING_PTR)headActionVar->Value(), changeType) == false)
		{
			return;
		}

		unsigned int revision = headRevVar->Atoi();
		unsigned int changelist = headChangeVar->Atoi();
		unsigned long long headTime = headTimeVar->Atoi64();
		unsigned long long headModTime = headModTimeVar->Atoi64();

		//if ((headRevVar->Atoi(&revision) == false) || (headChangeVar->Atoi(&changelist) == false)
		//	|| (headTimeVar->Atoi64(&headTime) == false) || (headModTimeVar->Atoi64(&headModTime) == false))
		//{
		//	return;
		//}

		if (changeType == ChangeType::Delete)
		{
			m_Callback((TRAW_STRING_PTR)depotFileVar->Value() + m_DepotPathPrefix.length(), (TRAW_STRING_PTR)depotFileVar->Value(), (unsigned int)changeType, (unsigned int)SizeInfoType::Binary, revision, changelist, headTime, headModTime, 0);
		}
		else
		{
			if (fileSizeVar == nullptr)
			{
				// TODO: Log this?
				return;
			}

			unsigned long long size = fileSizeVar->Atoi64();
			FileType::Flags type;

			if (ToSizeInfoType2(*headTypeVar, type) == false)
			{
				// TODO: Log this
				// GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

				return;
			}

			m_Callback((TRAW_STRING_PTR)streamFileVar->Value() + m_DepotPathPrefix.length(), (TRAW_STRING_PTR)depotFileVar->Value(), (unsigned int)changeType, (unsigned int)type, revision, changelist, headTime, headModTime, size);
		}
	}
};

class DepotDirRecordBuilder : public FileRecordBuilder
{
private:
	T_ModuleApi_DepotDirRecordCallback m_Callback;

	std::string m_DepotPathPrefix;

public:
	DepotDirRecordBuilder(TRAW_STRING_PTR depotPath, T_ModuleApi_DepotDirRecordCallback callback) :
		FileRecordBuilder(std::string())
	{
		m_Callback = callback;
		m_DepotPathPrefix = depotPath;
	}

private:
	StrRef m_StreamDirVarName = StrRef("streamDir");
	StrRef m_DirVarName = StrRef("dir");

public:
	virtual bool HandlesStat() override
	{
		return true;
	}

	virtual void HandleStat(StrDict* dict) override
	{
		StrPtr* streamDirVar = dict->GetVar(m_StreamDirVarName);
		StrPtr* dirVar = dict->GetVar(m_DirVarName);

		if ((streamDirVar == nullptr) || (dirVar == nullptr))
		{
			// TODO: Log this?
			return;
		}

		m_Callback((TRAW_STRING_PTR)streamDirVar->Value() + m_DepotPathPrefix.length(), (TRAW_STRING_PTR)dirVar->Value());
	}
};

/// <summary>
/// Directory record builder for fstat-based queries on streams, expects physical depot path (`dir`) and stream-mapped path (`streamDir`) in input fstat tags (so e.g. `//a/b/c` and `//$(Depot)/$(VirtualStream)/d`).
/// </summary>
class StreamDirRecordBuilder : public FileRecordBuilder
{
public:
	std::map<std::string, std::string> m_StreamDirToDepotPath;

	StreamDirRecordBuilder() :
		FileRecordBuilder(std::string())
	{
	}

private:
	StrRef m_StreamDirVarName = StrRef("streamDir");
	StrRef m_DirVarName = StrRef("dir");

public:
	virtual bool HandlesStat() override
	{
		return true;
	}

	virtual void HandleStat(StrDict* dict) override
	{
		StrPtr* streamDirVar = dict->GetVar(m_StreamDirVarName);
		StrPtr* dirVar = dict->GetVar(m_DirVarName);

		if ((streamDirVar == nullptr) || (dirVar == nullptr))
		{
			// TODO: Log this?
			return;
		}

		// Note: as of 2025.1 server can report BAD path mappings for excluded paths. The "contains" is just a hack trying to minimize the damage
		if (m_StreamDirToDepotPath.find(streamDirVar->Value()) == m_StreamDirToDepotPath.end())
		{
			m_StreamDirToDepotPath[streamDirVar->Value()] = dirVar->Value();
		}
	}
};

class DepotDirRecordBuilder3 : public FileRecordBuilder
{
public:
	std::set<std::string> m_DepotPaths;

	DepotDirRecordBuilder3() :
		FileRecordBuilder(std::string())
	{
	}

private:
	StrRef m_DirVarName = StrRef("dir");

public:
	virtual bool HandlesStat() override
	{
		return true;
	}

	virtual void HandleStat(StrDict* dict) override
	{
		StrPtr* dirVar = dict->GetVar(m_DirVarName);

		if (dirVar == nullptr)
		{
			// TODO: Log this?
			return;
		}

		m_DepotPaths.insert(dirVar->Value());
	}
};

/*
Check string is end with extension/suffix
Proudly found on https://stackoverflow.com/questions/874134/find-out-if-string-ends-with-another-string-in-c
*/
bool strEndWith(char* str, const char* suffix, unsigned int& start)
{
	size_t strLen = strlen(str);
	size_t suffixLen = strlen(suffix);

	if (suffixLen <= strLen)
	{
		start = (unsigned int) (strLen - suffixLen);

		return strncmp(str + strLen - suffixLen, suffix, suffixLen) == 0;
	}

	return false;
}

static bool ends_with(const std::string& str, const std::string& suffix)
{
	return str.size() >= suffix.size() && str.compare(str.size() - suffix.size(), suffix.size(), suffix) == 0;
}

class NullLogger : public ILogger
{
public:
	virtual void Log(LogLevel /*level*/, const char* /*format*/, ...) override
	{
	}
};

NullLogger g_NullLogger;

ApiResult PreInitialize()
{
	return ApiResult::Success;
}

void DebugOutputHookInst(void* context, const StrPtr* buffer)
{
	GetContext(context)->Log(LogLevel::Warning, "P4 debug:");
	GetContext(context)->Log(LogLevel::Warning, buffer->Text());
}

ApiResult Initialize(THANDLE_TYPE *handle, T_ModuleApi_TraceCallback handleTraceMessage, int debugLevel)
{
	*handle = CreateContext();

	if (*handle == 0)
	{
		return ApiResult::Error;
	}

	GetContext(*handle)->Init(handleTraceMessage);

	if (debugLevel >= 0)
	{
		P4DebugConfig debugHelper;

		p4debug.SetLevel(debugLevel);

		debugHelper.SetOutputHook(*handle, DebugOutputHookInst);
		debugHelper.Install();
	}

	return ApiResult::Success;
}

ApiResult Finalize(THANDLE_TYPE handle)
{
	GetContext(handle)->Finalize();
	DestroyContext(handle);

	return ApiResult::Success;
}

ApiResult Tick(THANDLE_TYPE handle, unsigned long long timestamp)
{
	GetContext(handle)->Tick(timestamp);

	return ApiResult::Success;
}

ApiResult ConfigureTimeoutBehavior(THANDLE_TYPE handle, TimeOutConfiguration& timeOutConfiguration)
{
	GlobalContext* context = GetContext(handle);

	if (context != nullptr)
	{
		return (context->ConfigureTimeoutBehavior(timeOutConfiguration) ? ApiResult::Success : ApiResult::Error);
	}

	return ApiResult::ContextNotFound;
}

class CustomKeepAlive: public KeepAlive
{
	GlobalContext& m_Context;

public:
	CustomKeepAlive(GlobalContext& context):
		m_Context(context)
	{
	}

	virtual ~CustomKeepAlive()
	{
	}

	virtual int	IsAlive()
	{
		return 1;
	}

	virtual void Clear()
	{
		KeepAlive::Clear();
	}

	virtual int	PollMs()
	{
		return 500;
	}
};

ApiResult PrintFileInternal2(GlobalContext *context, Connection &c, TRAW_STRING_PTR /*server*/, TRAW_STRING_PTR /*user*/, TRAW_STRING_PTR /*tickets*/, TRAW_STRING_PTR depotPath, unsigned long long revision, bool isChangelist, bool isShelve, T_ModuleApi_ContentCallback handleContent, bool streamFullFile, unsigned long long offset, unsigned long long length, PrintLineEndingFormat /* lineEndFormat */, bool verbose)
{
	TBYTE_ARRAY args[10]; // = { "-q", "-o", "c:\\tmpfile.x", depotPath };

	args[0] = (TBYTE_ARRAY)"-q";
	args[1] = (TBYTE_ARRAY)"-o";
	args[2] = (TBYTE_ARRAY)"c:\\tmpfile.x";

	int nextArg = 3;
	char buf[64], buffOff[32], buffSize[32];

	if (streamFullFile == false)
	{
		args[nextArg++] = (TBYTE_ARRAY)"--offset";
		sprintf_s(buffOff, "%llu", offset);
		args[nextArg++] = buffOff;
		args[nextArg++] = (TBYTE_ARRAY)"--size";
		sprintf_s(buffSize, "%llu", length);
		args[nextArg++] = buffSize;
	}

	std::string path = depotPath;

	if (isChangelist)
	{
		path.append("@");
	}
	else if (isShelve)
	{
		path.append("@=");
	}
	else
	{
		path.append("#");
	}

	sprintf_s(buf, "%llu", revision);
	path.append(buf);
	args[nextArg] = (TBYTE_ARRAY)path.c_str();

	c.ServerApi().SetArgv(nextArg + 1, args);

	// Create 'client object'
	PrintClientUser clientUser(handleContent, *context, depotPath, (TRAW_STRING_PTR) (streamFullFile ? "Full file" : "Fragment"), verbose);

	context->Log(verbose ? LogLevel::Warning : LogLevel::Verbose, "Printing file '%s' (%p; %s) (%llu, %llu)", depotPath, &clientUser, streamFullFile ? "Full file" : "Fragment", offset, length);

	// Invoke the operation
	// CustomKeepAlive ka(*context);

	c.ServerApi().SetBreak(&c);
	c.ServerApi().Run("print", &clientUser);
	c.ServerApi().SetBreak(nullptr);

	if (c.IsAborted())
	{
		context->Log(LogLevel::Error, "Keep alive on %p (%s) timed out", context, depotPath);

		return ApiResult::Error;
	}

	// TODO When is this set?
	int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

	if (errorLevel != 0)
	{
		context->Log(LogLevel::Error, "Print failed?");

		return ApiResult::Error;
	}

	if (clientUser.HasErrors())
	{
		context->Log(LogLevel::Error, "Print client user has errors");

		// TODO: This also died for warnings earlier? It would be great to repro and check it now works a-ok.
		return ApiResult::Error;
	}

	if (clientUser.HasWarnings())
	{
		context->Log(LogLevel::Warning, "Print client user for '%s' has warnings?", depotPath);
	}

	return ApiResult::Success;
}

ApiResult PrintFileToPathInternal(GlobalContext* context, Connection& c, TRAW_STRING_PTR depotPath, unsigned long long revision, bool isChangelist, bool isShelve, TRAW_STRING_PTR localPath, bool verbose)
{
	TBYTE_ARRAY args[10]; // = { "-q", "-o", "c:\\tmpfile.x", depotPath };

	args[0] = (TBYTE_ARRAY)"-q";
	args[1] = (TBYTE_ARRAY)"-o";
	args[2] = (TBYTE_ARRAY) localPath;

	int nextArg = 3;
	char buf[64];

	std::string path = depotPath;

	if (isChangelist)
	{
		path.append("@");
	}
	else if (isShelve)
	{
		path.append("@=");
	}
	else
	{
		path.append("#");
	}

	sprintf_s(buf, "%llu", revision);
	path.append(buf);
	args[nextArg] = (TBYTE_ARRAY)path.c_str();

	c.ServerApi().SetArgv(nextArg + 1, args);

	// Create 'client object'
	PrintToFileClientUser clientUser(*context, depotPath, verbose);

	context->Log(verbose ? LogLevel::Warning : LogLevel::Verbose, "Priting file '%s' (%p; full)", depotPath, &clientUser);

	// Invoke the operation
	// CustomKeepAlive ka(*context);

	c.ServerApi().SetBreak(&c);
	c.ServerApi().Run("print", &clientUser);
	c.ServerApi().SetBreak(nullptr);

	if (c.IsAborted())
	{
		context->Log(LogLevel::Error, "Keep alive on %p (%s) timed out", context, depotPath);

		return ApiResult::Error;
	}

	// TODO When is this set?
	int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

	if (errorLevel != 0)
	{
		context->Log(LogLevel::Error, "Print failed?");

		return ApiResult::Error;
	}

	if (clientUser.HasErrors())
	{
		context->Log(LogLevel::Error, "Print client user has errors");

		// TODO: This also died for warnings earlier? It would be great to repro and check it now works a-ok.
		return ApiResult::Error;
	}

	if (clientUser.HasWarnings())
	{
		context->Log(LogLevel::Warning, "Print client user for '%s' has warnings?", depotPath);
	}

	return ApiResult::Success;
}

ApiResult GetNodeContentInternal(Connection &c, TRAW_STRING_PTR depotPath, TRAW_STRING_PTR fieldSetString, int targetChangelist, int safeChangelist, int* actualChangelist, T_ModuleApi_StandardOutputCallback handleContentCallback, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback)
{
	// Sanitize
	if (actualChangelist == nullptr)
	{
		return ApiResult::Error;
	}

	*actualChangelist = 0;

	// Get lead revision on `depotPath` as of `targetChangelist`
	{
		std::string path = depotPath;

		if (path.length() == 0)
		{
			return ApiResult::Error;
		}

		if ((*path.rbegin() != '/') && (*path.rbegin() != '\\'))
		{
			path.append("/...");
		}
		else
		{
			path.append("...");
		}

		char buf[64];

		path.append("@");
		sprintf_s(buf, "%d", targetChangelist);
		path.append(buf);

		TBYTE_ARRAY args[3]; // = { "-m", "1", "//path/...@rev" };

		args[0] = (TBYTE_ARRAY)"-m";
		args[1] = (TBYTE_ARRAY)"1";
		args[2] = (TBYTE_ARRAY)path.c_str();

		c.ServerApi().SetArgv(3, args);

		// Create 'client object'
		ChangesClientUser_Old clientUser(handleContentCallback);

		// Invoke the operation
		// Get the last change from the output!
		c.ServerApi().Run("changes", &clientUser);

		if (clientUser.m_ErrorsSeen)
		{
			return ApiResult::Error;
		}

		if (clientUser.m_ParsedAnything)
		{
			*actualChangelist = clientUser.m_LastChangelist;

			if ((clientUser.m_LastChangelist <= (unsigned int) safeChangelist))
			{
				// I can just ignore this - last cl is safe already
				return ApiResult::Success;
			}
		}
		else
		{
			// There are no revisions to talk about in this node -> no content, just call it a day.
			*actualChangelist = -1;

			return ApiResult::Success;
		}

		int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

		if (errorLevel != 0)
		{
			return ApiResult::Error;
		}
	}

	// Now I know last CL is newer than my safe CL & I need to query all the info I can
	{
		std::string path = depotPath;

		if (path.length() == 0)
		{
			return ApiResult::Error;
		}

		if ((*path.rbegin() != '/') && (*path.rbegin() != '\\'))
		{
			path.append("/*");
		}
		else
		{
			path.append("*");
		}

		char buf[64];

		path.append("@");
		sprintf_s(buf, "%d", targetChangelist);
		path.append(buf);

		// I'm querying `p4 fstat -Dl -F "^headAction=delete & ^headAction=move/delete" -T "depotFile, headAction, headType, headRev, headChange, headTime, headModTime, dir" //test/test_content_1/*@3` and the field set is given by `fieldSetString`.

		TCONST_BYTE_ARRAY args[7]; // = { "-m", "1", "//path/...@rev" };

		args[0] = "-Ol";
		args[1] = "-Dl";
		args[2] = "-F";
		args[3] = "^headAction=delete & ^headAction=move/delete";
		args[4] = "-T";
		args[5] = fieldSetString;
		args[6] = path.c_str();

		c.ServerApi().SetArgv(7, (char * const *) args);

		// Create 'client object'
		ContentClientUser clientUser(handleNodeContentCallback, nullptr, c.GetLogger());

		// Invoke the operation
		// Get the last change from the output!
		c.ServerApi().Run("fstat", &clientUser);

		int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

		if (errorLevel != 0)
		{
			return ApiResult::Error;
		}
	}

	return ApiResult::Success;
}

// TODO: All these should be moved into context as regular methods there

ApiResult GetNodeContent(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, TRAW_STRING_PTR fieldSetString, int targetChangelist, int safeChangelist, int* actualChangelist, T_ModuleApi_StandardOutputCallback handleContentCallback, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	ApiResult res = GetNodeContentInternal(*c, depotPath, fieldSetString, targetChangelist, safeChangelist, actualChangelist, handleContentCallback, handleNodeContentCallback);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult GetStreamNodeDirsInternal(Connection& c, TRAW_STRING_PTR depotPath, int targetChangelist, FileRecordBuilder &recordBuilder)
{
	std::string path = depotPath;

	if (path.length() == 0)
	{
		return ApiResult::Error;
	}

	if ((*path.rbegin() != '/') && (*path.rbegin() != '\\'))
	{
		path.append("/*");
	}
	else
	{
		path.append("*");
	}

	char buf[64];

	path.append("@");
	sprintf_s(buf, "%d", targetChangelist);
	path.append(buf);

	// Query stream directories
	{
		// I'm querying `p4 dirs --streamviews //<stream>/<path>/*@<revision>`
		TCONST_BYTE_ARRAY args[2];

		args[0] = "--streamviews";
		args[1] = path.c_str();

		c.ServerApi().SetArgv(2, (char* const*)args);

		// Create 'client object'
		ContentClientUser clientUser(nullptr, &recordBuilder, c.GetLogger());

		c.ServerApi().Run("dirs", &clientUser);

		int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

		if (errorLevel != 0)
		{
			return ApiResult::Error;
		}
	}

	return ApiResult::Success;
}

ApiResult GetStreamNodeDirs2Internal(Connection& c, const std::string& streamPath, int targetChangelist, T_ModuleApi_DepotDirRecordCallback contentCallback)
{
	// I'm querying `p4 dirs --streamviews //<stream>/<path>/*@<revision>`
	StreamDirRecordBuilder builder;
	ApiResult result = GetStreamNodeDirsInternal(c, (TRAW_STRING_PTR) streamPath.c_str(), targetChangelist, builder);

	if (result != ApiResult::Success)
	{
		return result;
	}

	// Note: `dirs --streamviews` does not work properly with revision specifier as of 2025.1, it yields _all_ dirs,
	// even those for deleted files.
	// As such I either need to accept those or run further commands to get _just_ what I want. Specifically:
	// `dirs <path1>*@rev <pathN>*@rev` where `pathN` is physical path reported by dirs

	char buf[64];

	sprintf_s(buf, "/*@%d", targetChangelist);

	// Get prefixes from all depot paths reported
	std::set<std::string> prefixes;

	for (auto& iterator : builder.m_StreamDirToDepotPath)
	{
		std::string& dirDepotPath = iterator.second;
		size_t lastSlash = dirDepotPath.find_last_of('/');

		if (lastSlash == std::string::npos)
		{
			// Log this?
		}
		else
		{
			std::string prefix = dirDepotPath.substr(0, lastSlash) + std::string(buf);

			prefixes.insert(prefix);
		}
	}

	// Construct new command line
	{
		if (prefixes.size() == 0)
		{
			return ApiResult::Success;
		}

		TCONST_BYTE_ARRAY *args = new TCONST_BYTE_ARRAY[prefixes.size()];
		int index = 0;

		for (auto& prefix : prefixes)
		{
			args[index++] = (TCONST_BYTE_ARRAY) prefix.c_str();
		}

		c.ServerApi().SetArgv(index, (char* const*)args);

		// Create 'client object'
		DepotDirRecordBuilder3 recordBuilder;
		ContentClientUser clientUser(nullptr, &recordBuilder, c.GetLogger());

		c.ServerApi().Run("dirs", &clientUser);
		delete[] args;

		int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

		if (errorLevel != 0)
		{
			return ApiResult::Error;
		}

		for (auto& iterator : builder.m_StreamDirToDepotPath)
		{
			std::string& dirDepotPath = iterator.second;

			if (recordBuilder.m_DepotPaths.find(dirDepotPath) == recordBuilder.m_DepotPaths.end())
			{
				// TODO: Log the skip?
				continue;
			}

			contentCallback((TRAW_STRING_PTR)iterator.first.c_str() + streamPath.length(), (TRAW_STRING_PTR)iterator.second.c_str());
		}
	}

	return ApiResult::Success;
}

ApiResult GetStreamNodeFilesInternal(Connection& c, TRAW_STRING_PTR streamPath, int targetChangelist, FileRecordBuilder &recordBuilder)
{
	std::string path = streamPath;

	if (path.length() == 0)
	{
		return ApiResult::Error;
	}

	if ((*path.rbegin() != '/') && (*path.rbegin() != '\\'))
	{
		path.append("/*");
	}
	else
	{
		path.append("*");
	}

	char buf[64];

	path.append("@");
	sprintf_s(buf, "%d", targetChangelist);
	path.append(buf);

	// Query files
	{
		// I'm querying `p4 fstat -Dl -F "^headAction=delete & ^headAction=move/delete" -T "streamFile, depotFile, headAction, headType, headRev, headChange, headTime, headModTime, dir" //test/test_content_1/*@3` and the field set is given by `fieldSetString`.
		TCONST_BYTE_ARRAY args[7]; // = { "-m", "1", "//path/...@rev" };

		args[0] = "-Ol";
		// No -Dl as it does not work with `--streamviews`
		args[1] = "--streamviews";
		args[2] = "-F";
		args[3] = "^headAction=delete & ^headAction=move/delete";
		args[4] = "-T";
		args[5] = "streamFile, depotFile, headAction, headType, headRev, headChange, headTime, headModTime, fileSize";
		args[6] = path.c_str();

		c.ServerApi().SetArgv(7, (char* const*)args);

		ContentClientUser clientUser(nullptr, &recordBuilder, c.GetLogger());

		c.ServerApi().Run("fstat", &clientUser);

		int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

		if (errorLevel != 0)
		{
			return ApiResult::Error;
		}
	}

	return ApiResult::Success;
}

ApiResult GetStreamNodeLastChangelistInternal(Connection& c, TRAW_STRING_PTR streamPath, int targetChangelist, int* actualChangelist)
{
	// Sanitize
	if (actualChangelist == nullptr)
	{
		return ApiResult::Error;
	}

	*actualChangelist = 0;

	// Get lead revision on `streamPath` as of `targetChangelist`
	{
		// TODO: Does this work for streams???
		// Dammit it does not
		std::string path = streamPath;

		if (path.length() == 0)
		{
			return ApiResult::Error;
		}

		if ((*path.rbegin() != '/') && (*path.rbegin() != '\\'))
		{
			path.append("/...");
		}
		else
		{
			path.append("...");
		}

		char buf[64];

		path.append("@");
		sprintf_s(buf, "%d", targetChangelist);
		path.append(buf);

		TBYTE_ARRAY args[3]; // = { "-m", "1", "//path/...@rev" };

		args[0] = (TBYTE_ARRAY)"-m";
		args[1] = (TBYTE_ARRAY)"1";
		args[2] = (TBYTE_ARRAY)path.c_str();

		c.ServerApi().SetArgv(3, args);

		ChangesClientUser clientUser;

		c.ServerApi().Run("changes", &clientUser);

		if (clientUser.m_ErrorsSeen)
		{
			return ApiResult::Error;
		}

		int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

		if (errorLevel != 0)
		{
			return ApiResult::Error;
		}

		if (clientUser.m_ParsedAnything)
		{
			*actualChangelist = clientUser.m_LastChangelist;
		}
		else
		{
			// There are no revisions to talk about in this node -> no content, just call it a day.
			*actualChangelist = -1;
		}
	}

	return ApiResult::Success;
}

ApiResult GetStreamNodeDirs(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR path, int targetChangelist, T_ModuleApi_DepotDirRecordCallback contentCallback, T_ModuleApi_IsCancelledCallback cancellationCallback)
{
	if (path == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR) "Cannot list stream directory entries: stream path not defined", LogLevel::Error);

		return ApiResult::Error;
	}

	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Tagged);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	c->BindCancellationCallback(cancellationCallback);

	std::string streamPath(path);

	while ((streamPath.length() > 0) && (*streamPath.rbegin() == '/'))
	{
		streamPath.pop_back();
	}

// Note: `dirs --streamviews` does not work properly with revision specifier, it yields _all_ dirs, even those for deleted files
// As such I either need to accept those or run further commands to get _just_ what I want. Specifically:
// `dirs <path1>*@rev <pathN>*@rev` where `pathN` is physical path reported by dirs

	// DepotDirRecordBuilder builder((TRAW_STRING_PTR) "", contentCallback);
	// ApiResult res = GetStreamNodeDirsInternal(*c, depotPath, targetChangelist, builder);
	ApiResult res = GetStreamNodeDirs2Internal(*c, streamPath, targetChangelist, contentCallback);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult GetStreamNodeFiles(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR path, int targetChangelist, T_ModuleApi_StreamFileRecordCallback contentCallback, T_ModuleApi_IsCancelledCallback cancellationCallback)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Tagged);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	c->BindCancellationCallback(cancellationCallback);

	std::string streamPath(path);

	while ((streamPath.length() > 0) && (*streamPath.rbegin() == '/'))
	{
		streamPath.pop_back();
	}

	StreamFileRecordBuilder builder((TRAW_STRING_PTR) streamPath.c_str(), contentCallback);
	ApiResult res = GetStreamNodeFilesInternal(*c, (TRAW_STRING_PTR) streamPath.c_str(), targetChangelist, builder);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult GetStreamNodeLastChangelist(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, int targetChangelist, int* actualChangelist)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Tagged);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	ApiResult res = GetStreamNodeLastChangelistInternal(*c, depotPath, targetChangelist, actualChangelist);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult PrintFile(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, int changelist, T_ModuleApi_ContentCallback handleContent, PrintLineEndingFormat lineEndFormat)
{
	Connection *c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	ApiResult res = PrintFileInternal2(GetContext(handle), *c, server, user, tickets, depotPath, (unsigned long long) changelist, true, false, handleContent, true, 0, 0, lineEndFormat, false);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult PrintFileToPath(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, int changelist, TRAW_STRING_PTR localPath)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR) "failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	ApiResult res = PrintFileToPathInternal(GetContext(handle), *c, depotPath, (unsigned long long) changelist, false, false, localPath, false);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult PrintFileByRevision(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, unsigned long long changelist, bool isShelve, T_ModuleApi_ContentCallback handleContent, bool streamFullFile, unsigned long long offset, unsigned long long length, PrintLineEndingFormat lineEndFormat, bool verbose)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	ApiResult res = PrintFileInternal2(GetContext(handle), *c, server, user, tickets, depotPath, changelist, false, isShelve, handleContent, streamFullFile, offset, length, lineEndFormat, verbose);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

class WorkspaceFileRecordBuilder: public FileRecordBuilder
{
private:
	T_ModuleApi_WorkspaceFileRecordCallback m_Callback;

	unsigned int m_DeletedFileFields = (unsigned int) FileFields::None;
	unsigned int m_ExitingFileFields = (unsigned int) FileFields::None;

public:
	WorkspaceFileRecordBuilder(TRAW_STRING_PTR workspace, T_ModuleApi_WorkspaceFileRecordCallback callback):
		FileRecordBuilder(std::string("//" + std::string(workspace) + "/"))
	{
		m_Callback = callback;

		m_DeletedFileFields = ((unsigned int) FileFields::DepotFile | (unsigned int)FileFields::HeadAction | (unsigned int)FileFields::HeadType | (unsigned int)FileFields::HeadRev | (unsigned int)FileFields::HeadChange | (unsigned int)FileFields::HeadTime | (unsigned int)FileFields::HeadModTime | (unsigned int)FileFields::LogicalPath);
		m_ExitingFileFields = ((unsigned int)m_DeletedFileFields | (unsigned int)FileFields::FileSize);
	}

	virtual bool Parse(TRAW_STRING_PTR data) final override
	{
		bool result = FileRecordBuilder::Parse(data);

		if (result == false)
		{
			return result;
		}

		if ((m_FileFieldsSeen & m_ExitingFileFields) == m_ExitingFileFields)
		{
			if (ends_with(m_DepotFile, m_LogicalPath))
			{
				m_Callback((TRAW_STRING_PTR)m_DepotFile.c_str(), nullptr, (unsigned int) (m_DepotFile.length() - m_LogicalPath.length()), (unsigned int)m_ChangeType, (unsigned int)m_SizeType, m_Revision, m_Changelist, m_HeadTime, m_HeadModTime, m_Size);
			}
			else
			{
				m_Callback((TRAW_STRING_PTR)m_DepotFile.c_str(), (TRAW_STRING_PTR) m_LogicalPath.c_str(), 0,(unsigned int) m_ChangeType, (unsigned int) m_SizeType, m_Revision, m_Changelist, m_HeadTime, m_HeadModTime, m_Size);
			}

			Reset();
		}
		else if (((m_FileFieldsSeen & m_DeletedFileFields) == m_DeletedFileFields) && (m_ChangeType == ChangeType::Delete))
		{
			if (ends_with(m_DepotFile, m_LogicalPath))
			{
				m_Callback((TRAW_STRING_PTR)m_DepotFile.c_str(), nullptr, (unsigned int)(m_DepotFile.length() - m_LogicalPath.length()), (unsigned int)m_ChangeType, (unsigned int)SizeInfoType::Binary, m_Revision, m_Changelist, m_HeadTime, m_HeadModTime, 0);
			}
			else
			{
				m_Callback((TRAW_STRING_PTR)m_DepotFile.c_str(), (TRAW_STRING_PTR)m_LogicalPath.c_str(), 0, (unsigned int)m_ChangeType, (unsigned int)SizeInfoType::Binary, m_Revision, m_Changelist, m_HeadTime, m_HeadModTime, 0);
			}

			Reset();
		}

		return true;
	}
};

class LibraryFileRecordBuilder : public FileRecordBuilder
{
private:
	T_ModuleApi_LibraryFileRecordCallback m_Callback;

	StrRef m_DepotFileVarName = StrRef("depotFile");
	StrRef m_LbrFileVarName = StrRef("lbrFile");
	StrRef m_LbrRevVarName = StrRef("lbrRev");

public:
	LibraryFileRecordBuilder(T_ModuleApi_LibraryFileRecordCallback callback) :
		FileRecordBuilder("")
	{
		m_Callback = callback;
	}

	virtual bool HandlesStat() override
	{
		return true;
	}

	virtual void HandleStat(StrDict* dict) override
	{
		StrPtr* depotPathVar = dict->GetVar(m_DepotFileVarName);
		StrPtr* lbrFileVar = dict->GetVar(m_LbrFileVarName);
		StrPtr* lbrRevVar = dict->GetVar(m_LbrRevVarName);

		if ((depotPathVar == nullptr) || (lbrFileVar == nullptr) || (lbrRevVar == nullptr))
		{
			// TODO: Log this?
			return;
		}

		m_Callback((TRAW_STRING_PTR)depotPathVar->Value(), (TRAW_STRING_PTR)lbrFileVar->Value(), (TRAW_STRING_PTR) lbrRevVar->Value());
	}
};

class WorkspaceLibraryFileRecordBuilder : public FileRecordBuilder
{
private:
	T_ModuleApi_WorkspaceLibraryFileRecordCallback m_Callback;

	unsigned int m_FileFields = ((unsigned int)FileFields::DepotFile | (unsigned int)FileFields::LibraryPath | (unsigned int)FileFields::LibraryRevision | (unsigned int)FileFields::HeadRev);

public:
	WorkspaceLibraryFileRecordBuilder(T_ModuleApi_WorkspaceLibraryFileRecordCallback callback) :
		FileRecordBuilder("")
	{
		m_Callback = callback;
	}

	virtual bool Parse(TRAW_STRING_PTR data) final override
	{
		if (FileRecordBuilder::Parse(data) == false)
		{
			return false;
		}

		if ((m_FileFieldsSeen & m_FileFields) == m_FileFields)
		{
			m_Callback((TRAW_STRING_PTR)m_DepotFile.c_str(), m_Revision, (TRAW_STRING_PTR)m_LibraryFile.c_str(), (TRAW_STRING_PTR)m_LibraryRevision.c_str());

			Reset();
		}

		return true;
	}
};

class DepotFileSizeRecordBuilder : public FileRecordBuilder
{
private:
	T_ModuleApi_DepotFileSizeRecordCallback m_Callback;

	unsigned int m_FileFields = ((unsigned int)FileFields::DepotFile | (unsigned int)FileFields::HeadRev | (unsigned int)FileFields::FileSize);

public:
	DepotFileSizeRecordBuilder(T_ModuleApi_DepotFileSizeRecordCallback callback) :
		FileRecordBuilder("")
	{
		m_Callback = callback;
	}

	virtual bool Parse(TRAW_STRING_PTR data) final override
	{
		if (FileRecordBuilder::Parse(data) == false)
		{
			return false;
		}

		if ((m_FileFieldsSeen & m_FileFields) == m_FileFields)
		{
			m_Callback((TRAW_STRING_PTR)m_DepotFile.c_str(), m_Revision, m_Size);

			Reset();
		}

		return true;
	}
};

ApiResult GetTreeContent(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, bool isStream, int targetChangelist, TRAW_STRING_PTR fieldSetString, T_ModuleApi_DepotFileRecordCallback handleNodeContentCallback, T_ModuleApi_IsCancelledCallback cancellationCallback)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Tagged);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acquire connection", LogLevel::Error);

		return ApiResult::Error;
	}

	c->BindCancellationCallback(cancellationCallback);

	ApiResult res = GetTreeContentInternal(*GetContext(handle), *c, depotPath, isStream, &targetChangelist, nullptr, fieldSetString, nullptr, new DepotFileRecordBuilder((TRAW_STRING_PTR) "", handleNodeContentCallback));

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult GetStreamTreeContent(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR path, int targetChangelist, TRAW_STRING_PTR fieldSetString, T_ModuleApi_StreamFileRecordCallback handleNodeContentCallback, T_ModuleApi_IsCancelledCallback cancellationCallback)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Tagged);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acquire connection", LogLevel::Error);

		return ApiResult::Error;
	}

	c->BindCancellationCallback(cancellationCallback);

	std::string streamPath(path);

	while ((streamPath.length() > 0) && (*streamPath.rbegin() == '/'))
	{
		streamPath.pop_back();
	}

	ApiResult res = GetTreeContentInternal(*GetContext(handle), *c, (TRAW_STRING_PTR) streamPath.c_str(), true, &targetChangelist, nullptr, fieldSetString, nullptr, new StreamFileRecordBuilder((TRAW_STRING_PTR) streamPath.c_str(), handleNodeContentCallback));

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult GetTreeContentInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR depotPath, bool isStream, int* targetChangelist, TRAW_STRING_PTR workspaceName, TRAW_STRING_PTR fieldSetString, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback, FileRecordBuilder* builder)
{
	// Query the content
	{
		std::string effectiveDepotPath = depotPath == nullptr ? "" : depotPath;
		std::string effectiveWorkspaceName = workspaceName == nullptr ? "" : workspaceName;
		std::string path;

		if (effectiveDepotPath.length() > 0)
		{
			if (targetChangelist == nullptr)
			{
				context.Log(LogLevel::Error, "Invalid parameters");

				return ApiResult::Error;
			}

			path = effectiveDepotPath;

			if ((*path.rbegin() != '/') && (*path.rbegin() != '\\'))
			{
				path.append("/...");
			}
			else
			{
				path.append("...");
			}

			char buf[64];

			path.append("@");
			sprintf_s(buf, "%d", *targetChangelist);
			path.append(buf);
		}
		else if (effectiveWorkspaceName.length() > 0)
		{
			path = "//";
			path.append(effectiveWorkspaceName);
			path.append("/...");

			Error e;

			c.ServerApi().DefineClient(effectiveWorkspaceName.c_str(), &e);

			if (e.Test() != 0)
			{
				context.Log(LogLevel::Error, "Unable to set current client");

				return ApiResult::Error;
			}

			path.append("@");
			path.append(effectiveWorkspaceName);
		}
		else
		{
			context.Log(LogLevel::Error, "Invalid parameters");

			return ApiResult::Error;
		}

		// I'm querying `p4 fstat -T "depotFile, headAction, headType, headRev, headChange, headTime, headModTime" //test/test_content_1/...@3`
		// or `p4 fstat -T "depotFile, headAction, headType, headRev, headChange, headTime, headModTime" //<workspace>/...`
		TCONST_BYTE_ARRAY args[7];
		int index = 0;

		args[index++] = "-T";
		args[index++] = fieldSetString;
		args[index++] = "-Olp";
		args[index++] = "-F";
		args[index++] = "^headAction=delete & ^headAction=move/delete";

		if (isStream)
		{
			args[index++] = "--streamviews";
		}

		args[index++] = path.c_str();

		c.ServerApi().SetArgv(index, (char* const*) args);

		// Create 'client object'
		ContentClientUser clientUser(handleNodeContentCallback, builder, c.GetLogger());

		// Invoke the operation
		c.ServerApi().SetBreak(&c);
		c.ServerApi().Run("fstat", &clientUser);
		c.ServerApi().SetBreak(nullptr);

		int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

		if (errorLevel != 0)
		{
			return ApiResult::Error;
		}

		if (c.IsAborted())
		{
			return ApiResult::Error;
		}

		if (clientUser.m_ErrorsSeen)
		{
			return ApiResult::Error;
		}
	}

	return ApiResult::Success;
}

ApiResult GetStream(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR streamPath, int revision, T_ModuleApi_StandardOutputCallback onBufferReadyInst)
{
	GetContext(handle)->Log((TRAW_STRING_PTR) "GetStream: starting", LogLevel::Info);

	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Tagged);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acquire connection", LogLevel::Error);

		return ApiResult::Error;
	}

	GetContext(handle)->Log((TRAW_STRING_PTR)"GetStream: connection acquired", LogLevel::Info);

	ApiResult res = GetStreamInternal(*GetContext(handle), *c, server, user, tickets, streamPath, revision, onBufferReadyInst);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	GetContext(handle)->Log(LogLevel::Info, (TRAW_STRING_PTR) "GetStream: done (%d)", res);

	return res;
}

ApiResult GetStreamInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR /*server*/, TRAW_STRING_PTR /*user*/, TRAW_STRING_PTR /*tickets*/, TRAW_STRING_PTR streamPath, int revision, T_ModuleApi_StandardOutputCallback onBufferReadyInst)
{
	// TODO: It can be invoked as `p4 -ztag stream -o //test/virtual_stream`
	// and it looks like
//... Stream //test/virtual_stream
//... Update 2023/08/20 00:30:38
//... Access 2023/08/20 00:30:38
//... Owner vv-test
//... Name virtual_stream
//... Parent //test/stream
//... Type virtual
//... Description Created by vv-test.
//
//... Options allsubmit unlocked notoparent nofromparent mergedown
//... ParentView inherit
//... Paths0 share ...
//... extraTag0 firmerThanParent
//... extraTagType0 word
//... firmerThanParent n/a
//... extraTag1 baseParent
//... extraTagType1 word
//... baseParent //test/stream
//... extraTag2 streamSpecDigest
//... extraTagType2 digest
//... streamSpecDigest 125C608D6D878959063168E77D2069D2

	// Sanitize

	//Connection c(g_NullLogger);
	//Error p4Error;

	//if (c.Init(server, user, tickets, &p4Error) == false)
	//{
	//	// TODO: Trace error/propagate info..
	//	return ApiResult::Error;
	//}

	//if (p4Error.IsError() != 0)
	//{
	//	// TODO: Trace error/propagate info..
	//	return ApiResult::Error;
	//}

	// Query the content
	{
		std::string path = streamPath;

		if (path.length() == 0)
		{
			return ApiResult::Error;
		}

		if (revision != -1)
		{
			char buf[64];

			path.append("@");
			sprintf_s(buf, "%d", revision);
			path.append(buf);
		}

		// I'm querying `p4 -ztag stream -o //test/virtual_stream@x`

		TCONST_BYTE_ARRAY args[2];

		args[0] = "-o";
		args[1] = path.c_str();

		c.ServerApi().SetArgv(2, (char* const*) args);

		// TODO: As of now this means I must not reuse the connection
		c.ServerApi().SetProtocol("tag", "");

		// Create 'client object'
		ChangesClientUser_Old clientUser(onBufferReadyInst);

		// Invoke the operation
		// Get the last change from the output!
		c.ServerApi().SetBreak(&c);
		c.ServerApi().Run("stream", &clientUser);
		c.ServerApi().SetBreak(nullptr);

		int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

		if (errorLevel != 0)
		{
			return ApiResult::Error;
		}

		if (c.IsAborted())
		{
			context.Log(LogLevel::Warning, "GetStream timed out.");

			return ApiResult::Error;
		}

		if (clientUser.m_ErrorsSeen)
		{
			return ApiResult::Error;
		}
	}

	return ApiResult::Success;
}

ApiResult GetShelve(THANDLE_TYPE /*handle*/, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, int revision, T_ModuleApi_StandardOutputCallback contentCallback)
{
	// TODO: It can be invoked as `p4 -ztag describe -s -S 25`
	// and it looks like
//... change 25
//... user vv-test
//... client vv-test_localhost_sample_content_3
//... time 1695931684
//... desc + Shelve test
//
//... status pending
//... changeType public
//... shelved
//... depotFile0 //depot/a/b/f
//... action0 add
//... type0 text
//... rev0 1
//... fileSize0 12
//... digest0 A215BE92A490A67FC1A4542E30E6D3A6
//... depotFile1 //depot/a/d
//... action1 edit
//... type1 text
//... rev1 1
//... fileSize1 15
//... digest1 9296AEF7287523B47D1812E6198B7C99

	// Sanitize
	Connection c(g_NullLogger, ConnectionContentMode::Tagged);
	Error p4Error;

	if (c.Init(server, user, tickets, trustFile, p4Error) == false)
	{
		// TODO: Trace error/propagate info..
		return ApiResult::Error;
	}

	if (p4Error.IsError() != 0)
	{
		// TODO: Trace error/propagate info..
		return ApiResult::Error;
	}

	// Query the content
	{
		std::string path;
		char buf[64];

		sprintf_s(buf, "%d", revision);
		path.append(buf);

		// I'm querying `p4 -ztag describe -s -S 25`

		TCONST_BYTE_ARRAY args[3];

		args[0] = "-s";
		args[1] = "-S";
		args[2] = path.c_str();

		c.ServerApi().SetArgv(3, (char* const*) args);

		// TODO: As of now this means I must not reuse the connection
		c.ServerApi().SetProtocol("tag", "");

		// Create 'client object'
		ChangesClientUser_Old clientUser(contentCallback);

		// Invoke the operation
		// Get the last change from the output!
		c.ServerApi().Run("describe", &clientUser);

		int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

		if (errorLevel != 0)
		{
			return ApiResult::Error;
		}

		if (clientUser.m_ErrorsSeen)
		{
			return ApiResult::Error;
		}
	}

	return ApiResult::Success;
}

ApiResult GetShelveContent(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, int shelveNumber, TRAW_STRING_PTR fieldSetString, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acquire connection", LogLevel::Error);

		return ApiResult::Error;
	}

	ApiResult res = GetShelveContentInternal(*GetContext(handle), *c, shelveNumber, fieldSetString, handleNodeContentCallback);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult GetShelveContentInternal(GlobalContext&, Connection& c, int shelveNumber, TRAW_STRING_PTR fieldSetString, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback)
{
	// Query the content
	{
		std::string path = "//...@=";

		char buf[64];

		sprintf_s(buf, "%d", shelveNumber);
		path.append(buf);

		// I'm querying `p4 fstat -T "depotFile, headAction, headType, headRev, headChange, headTime, headModTime" //...@=3`
		TCONST_BYTE_ARRAY args[4];

		args[0] = "-T";
		args[1] = fieldSetString;
		args[2] = "-Ol";
		args[3] = path.c_str();

		c.ServerApi().SetArgv(4, (char* const*)args);

		// Create 'client object'
		ContentClientUser clientUser(handleNodeContentCallback, nullptr, c.GetLogger());

		// Invoke the operation
		// Get the last change from the output!
		c.ServerApi().SetBreak(&c);
		c.ServerApi().Run("fstat", &clientUser);
		c.ServerApi().SetBreak(nullptr);

		int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

		if (errorLevel != 0)
		{
			return ApiResult::Error;
		}

		if (c.IsAborted())
		{
			return ApiResult::Error;
		}

		if (clientUser.m_ErrorsSeen)
		{
			return ApiResult::Error;
		}
	}

	return ApiResult::Success;
}

ApiResult GetWorkspaceContent(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR workspace, TRAW_STRING_PTR prefix, TRAW_STRING_PTR fieldSetString, T_ModuleApi_WorkspaceFileRecordCallback handleNodeContentCallback, T_ModuleApi_IsCancelledCallback cancellationCallback)
{
	UNUSED_VARIABLE(prefix);

	// TODO: This should be telemetry instead/in addition to logging
	GetContext(handle)->Log((TRAW_STRING_PTR)"GetWorkspaceContent: starting", LogLevel::Info);

	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acquire connection", LogLevel::Error);

		return ApiResult::Error;
	}

	GetContext(handle)->Log((TRAW_STRING_PTR)"GetWorkspaceContent: connection acquired", LogLevel::Verbose);

	c->BindCancellationCallback(cancellationCallback);

	ApiResult res = GetTreeContentInternal(*GetContext(handle), *c, nullptr, false, nullptr, workspace, fieldSetString, nullptr, new WorkspaceFileRecordBuilder(workspace, handleNodeContentCallback));

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);
	GetContext(handle)->Log(LogLevel::Verbose, (TRAW_STRING_PTR)"GetWorkspaceContent: done (%d)", res);

	return res;
}

FileSys* PrintClientUser::File(FileSysType type)
{
	if (m_Verbose)
	{
		m_GlobalContext.Log(LogLevel::Warning, "Creating TransientFileSys instance");
	}

	return new TransientFileSys(type, this, m_HandleContent, m_DepotPath, m_Tag);
}

FileSys* PrintToFileClientUser::File(FileSysType type)
{
	FileSys *fs = ClientUser::File(type);

	if (fs != nullptr)
	{
		// Forcing RW to avoid "need to reset read-only flag before renaming"
		fs->Perms(FilePerm::FPM_RW);
	}

	return fs;
}

API_EXPORT ApiResult CreateStreamWorkspace(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, TRAW_STRING_PTR workspaceName)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	ApiResult res = CreateStreamWorkspaceInternal(*GetContext(handle), *c, server, user, tickets, depotPath, workspaceName);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

API_EXPORT ApiResult CreateWorkspace(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, TRAW_STRING_PTR workspaceName)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	ApiResult res = CreateWorkspaceInternal(*GetContext(handle), *c, server, user, tickets, depotPath, workspaceName);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

API_EXPORT ApiResult DestroyWorkspace(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR workspaceName)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	ApiResult res = DestroyWorkspaceInternal(*GetContext(handle), *c, server, user, tickets, workspaceName);
	
	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

API_EXPORT ApiResult GetWorkspaceSizes(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR workspaceName, int revision, T_ModuleApi_DepotFileSizeRecordCallback contentCallback, T_ModuleApi_IsCancelledCallback cancellationCallback)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Tagged);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}
	
	c->BindCancellationCallback(cancellationCallback);

	DepotFileSizeRecordBuilder builder(contentCallback);
	ApiResult res = GetWorkspaceSizesInternal(*GetContext(handle), *c, server, user, tickets, workspaceName, revision, &builder);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult CreateStreamWorkspaceInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR /*server*/, TRAW_STRING_PTR user, TRAW_STRING_PTR /*tickets*/, TRAW_STRING_PTR streamName, TRAW_STRING_PTR workspaceName)
{
	context.Log(LogLevel::Verbose, "Creating workspace '%s' for stream '%s'...", workspaceName, streamName);
	
	StrBuf clientSpec;

	clientSpec.Append("Client: ");
	clientSpec.Append(workspaceName);
	clientSpec.Append("\n\nOwner: ");
	clientSpec.Append(user);
	clientSpec.Append("\n\nRoot: ");
	clientSpec.Append("c:\\");
	clientSpec.Append("\n\nStream: ");
	clientSpec.Append(streamName);
	clientSpec.Append("\n\n");

	TBYTE_ARRAY args[10] = { 0 }; // = { "-i" };

	args[0] = (TBYTE_ARRAY) "-i";

	// int nextArg = 1;

	c.ServerApi().SetArgv(1, args);

	// Create 'client object'
	InputClientUser clientUser(clientSpec.Text());

	// Invoke the operation
	c.ServerApi().SetBreak(&c);
	c.ServerApi().Run("client", &clientUser);
	c.ServerApi().SetBreak(nullptr);

	if (c.IsAborted())
	{
		context.Log(LogLevel::Error, "Keep alive on %p timed out", &context);

		return ApiResult::Error;
	}

	int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

	if (errorLevel != 0)
	{
		return ApiResult::Error;
	}

	if (clientUser.m_ErrorsSeen)
	{
		return ApiResult::Error;
	}

	// Clone the connection to server

	return ApiResult::Success;
}

ApiResult CreateWorkspaceInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR /*server*/, TRAW_STRING_PTR user, TRAW_STRING_PTR /*tickets*/, TRAW_STRING_PTR streamName, TRAW_STRING_PTR workspaceName)
{
	context.Log(LogLevel::Verbose, "Creating workspace '%s' for depot path '%s'...", workspaceName, streamName);

	StrBuf clientSpec;

	clientSpec.Append("Client: ");
	clientSpec.Append(workspaceName);
	clientSpec.Append("\n\nOwner: ");
	clientSpec.Append(user);
	clientSpec.Append("\n\nRoot: ");
	clientSpec.Append("c:\\");
	clientSpec.Append("\n\nView:\n\t");
	clientSpec.Append(streamName);
	clientSpec.Append("/... //");
	clientSpec.Append(workspaceName);
	clientSpec.Append("/...");
	clientSpec.Append("\n\n");

	TBYTE_ARRAY args[10] = { 0 }; // = { "-i" };

	args[0] = (TBYTE_ARRAY)"-i";

	c.ServerApi().SetArgv(1, args);

	// Create 'client object'
	InputClientUser clientUser(clientSpec.Text());

	// Invoke the operation
	c.ServerApi().Run("client", &clientUser);

	int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

	if (errorLevel != 0)
	{
		return ApiResult::Error;
	}

	if (clientUser.m_ErrorsSeen)
	{
		return ApiResult::Error;
	}

	// Clone the connection to server

	return ApiResult::Success;
}

ApiResult DestroyWorkspaceInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR /*server*/, TRAW_STRING_PTR /*user*/, TRAW_STRING_PTR /*tickets*/, TRAW_STRING_PTR workspaceName)
{
	context.Log(LogLevel::Verbose, "Destroying workspace '%s'...", workspaceName);

	TBYTE_ARRAY args[10] = { 0 }; // = { "-i" };

	args[0] = (TBYTE_ARRAY)"-d";
	args[1] = (TBYTE_ARRAY) workspaceName;

	c.ServerApi().SetArgv(2, args);

	// Create 'client object'
	InputClientUser clientUser("");

	// Invoke the operation
	c.ServerApi().Run("client", &clientUser);

	int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

	if (errorLevel != 0)
	{
		return ApiResult::Error;
	}

	if (clientUser.m_ErrorsSeen)
	{
		return ApiResult::Error;
	}

	// Clone the connection to server

	return ApiResult::Success;
}

ApiResult PrintWorkspaceInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR workspaceName, TRAW_STRING_PTR format, T_ModuleApi_Standard1OutputCallback callback)
{
	context.Log(LogLevel::Verbose, "Printing workspace '%s'...", workspaceName);

	TBYTE_ARRAY args[10] = { 0 }; // = { "-i" };
	int index = 0;
	std::string effectiveFormat = format == nullptr ? "" : format;

	if (effectiveFormat.empty() == false)
	{
		//args[index++] = (TBYTE_ARRAY)"-F";
		//args[index++] = (TBYTE_ARRAY) effectiveFormat.c_str();
	}

	// args[index++] = (TBYTE_ARRAY)"client";
	args[index++] = (TBYTE_ARRAY)"-o";
	args[index++] = (TBYTE_ARRAY)workspaceName;

	c.ServerApi().SetArgv(index, args);

	// Create 'client object'
	ContentClientUser clientUser(callback, nullptr, c.GetLogger());

	// Invoke the operation
	c.ServerApi().Run("client", &clientUser);

	int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

	if (errorLevel != 0)
	{
		return ApiResult::Error;
	}

	if (clientUser.m_ErrorsSeen)
	{
		return ApiResult::Error;
	}

	// Clone the connection to server

	return ApiResult::Success;
}

ApiResult PrintWorkspace(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR workspaceName, TRAW_STRING_PTR format, bool tagged, T_ModuleApi_Standard1OutputCallback callback)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, tagged ? ConnectionContentMode::Tagged : ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	if (tagged)
	{
		c->ServerApi().SetProtocol("tag", format == nullptr ? "" : format);
	}

	ApiResult res = PrintWorkspaceInternal(*GetContext(handle), *c, workspaceName, format, callback);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult SyncWorkspaceOnServerInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR workspaceName, unsigned long revision, T_ModuleApi_Standard1OutputCallback callback)
{
	context.Log(LogLevel::Verbose, "Syncing workspace '%s' on server to '%u'...", workspaceName, revision);

	std::string workspaceSyncSpec;
	char rev[32] = { 0 };

	workspaceSyncSpec.append("//");
	workspaceSyncSpec.append((TBYTE_ARRAY)workspaceName);
	workspaceSyncSpec.append("/...@");

	TBYTE_ARRAY args[10] = { 0 }; // = { "-i" };
	int index = 0;

	sprintf_s(rev, "%lu", revision);
	workspaceSyncSpec.append(rev);

	args[index++] = (TBYTE_ARRAY) "-k";
	args[index++] = (TBYTE_ARRAY) "-q";
	args[index++] = (TBYTE_ARRAY) workspaceSyncSpec.c_str();

	c.ServerApi().SetArgv(index, args);

	// Create 'client object'
	ContentClientUser clientUser(callback, nullptr, c.GetLogger());

	// Invoke the operation
	c.ServerApi().SetClient(workspaceName);

	c.ServerApi().SetBreak(&c);
	c.ServerApi().Run("sync", &clientUser);
	c.ServerApi().SetBreak(nullptr);

	if (c.IsAborted())
	{
		context.Log(LogLevel::Error, "Keep alive on %p timed out", &context);

		return ApiResult::Error;
	}

	int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

	if (errorLevel != 0)
	{
		return ApiResult::Error;
	}

	if (clientUser.m_ErrorsSeen)
	{
		return ApiResult::Error;
	}

	// Clone the connection to server

	return ApiResult::Success;
}

ApiResult SyncWorkspaceOnServer(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR workspaceName, unsigned long revision, T_ModuleApi_Standard1OutputCallback callback)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Tagged);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	ApiResult res = SyncWorkspaceOnServerInternal(*GetContext(handle), *c, workspaceName, revision, callback);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult GetWorkspaceSizesInternal(GlobalContext& context, Connection& c, TRAW_STRING_PTR /*server*/, TRAW_STRING_PTR /*user*/, TRAW_STRING_PTR /*tickets*/, TRAW_STRING_PTR workspaceName, int revision, FileRecordBuilder* handleNodeContentCallback)
{
	context.Log(LogLevel::Verbose, "Milking workspace '%s'...", workspaceName);

	TBYTE_ARRAY args[10] = { 0 }; // = { "-i" };

	args[0] = (TBYTE_ARRAY)"-C";

	std::string path = "//...";

	if (revision != -1)
	{
		char buf[64];

		path.append("@");
		sprintf_s(buf, "%d", revision);
		path.append(buf);
	}
	else
	{
		path.append("@");
		path.append(workspaceName);
	}

	args[1] = (TBYTE_ARRAY) path.c_str();

	int nextArg = 2;

	c.ServerApi().SetArgv(nextArg, args);
	c.ServerApi().SetProtocol("tag", "");

	// Create 'client object'
	ContentClientUser clientUser(nullptr, handleNodeContentCallback, c.GetLogger());
	
	// Invoke the operation
	c.ServerApi().SetClient(workspaceName);

	c.ServerApi().SetBreak(&c);
	c.ServerApi().Run("sizes", &clientUser);
	c.ServerApi().SetBreak(nullptr);

	if (c.IsAborted())
	{
		context.Log(LogLevel::Error, "Keep alive on %p timed out", &context);

		return ApiResult::Error;
	}

	int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

	if (errorLevel != 0)
	{
		return ApiResult::Error;
	}

	if (clientUser.m_ErrorsSeen)
	{
		return ApiResult::Error;
	}

	// Clone the connection to server

	return ApiResult::Success;
}

ApiResult GetPathKeys(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, RequestScope scope, TRAW_STRING_PTR depotPath, int targetChangelist, T_ModuleApi_LibraryFileRecordCallback handleLibraryFileRecordCallback)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, (scope == RequestScope::Stream) ? ConnectionContentMode::Tagged : ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acquire connection", LogLevel::Error);

		return ApiResult::Error;
	}

	LibraryFileRecordBuilder builder(handleLibraryFileRecordCallback);
	ApiResult res = GetPathKeysInternal(*GetContext(handle), *c, scope, depotPath, targetChangelist, &builder);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult GetWorkspaceKeys(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR workspaceName, T_ModuleApi_WorkspaceLibraryFileRecordCallback handleLibraryFileRecordCallback)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acquire connection", LogLevel::Error);

		return ApiResult::Error;
	}

	WorkspaceLibraryFileRecordBuilder builder(handleLibraryFileRecordCallback);
	ApiResult res = GetWorkspacePathKeysInternal(*c, workspaceName, &builder);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult GetPathKeysInternal(GlobalContext& /*context*/, Connection& c, RequestScope scope, TRAW_STRING_PTR depotPath, int targetChangelist, FileRecordBuilder *recordBuilder)
{
	// Query the content
	{
		std::string path = depotPath;

		if (path.length() == 0)
		{
			return ApiResult::Error;
		}

		switch (scope)
		{
		case RequestScope::File:
			break;

		case RequestScope::Directory:
			if ((*path.rbegin() != '/') && (*path.rbegin() != '\\'))
			{
				path.append("/*");
			}
			else
			{
				path.append("*");
			}
			break;

		case RequestScope::SubTree:
		case RequestScope::Stream:
			if ((*path.rbegin() != '/') && (*path.rbegin() != '\\'))
			{
				path.append("/...");
			}
			else
			{
				path.append("...");
			}
			break;

		default:
			return ApiResult::Error;
		}

		char buf[64];

		path.append("@");
		sprintf_s(buf, "%d", targetChangelist);
		path.append(buf);

		// I'm querying `p4 fstat -Oc -T "depotFile, lbrFile, lbrRev" //test/test_content_1/file@3`

		TCONST_BYTE_ARRAY args[7];
		int index = 0;

		args[index++] = "-T";
		args[index++] = "depotFile, lbrFile, lbrRev";
		args[index++] = "-F";
		args[index++] = "^headAction=delete & ^headAction=move/delete";
		args[index++] = "-Oc";

		if (scope == RequestScope::Stream)
		{
			args[index++] = "--streamviews";
		}

		args[index++] = path.c_str();

		c.ServerApi().SetArgv(index, (char* const*)args);

		// Create 'client object'
		ContentClientUser clientUser(nullptr, recordBuilder, c.GetLogger());

		// Invoke the operation
		// Get the last change from the output!
		c.ServerApi().SetBreak(&c);
		c.ServerApi().Run("fstat", &clientUser);
		c.ServerApi().SetBreak(nullptr);

		int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

		if (errorLevel != 0)
		{
			return ApiResult::Error;
		}

		if (c.IsAborted())
		{
			return ApiResult::Error;
		}

		if (clientUser.m_ErrorsSeen)
		{
			return ApiResult::Error;
		}
	}

	return ApiResult::Success;
}

ApiResult GetWorkspacePathKeysInternal(Connection& c, TRAW_STRING_PTR workspaceName, FileRecordBuilder* recordBuilder)
{
	if (workspaceName == nullptr)
	{
		return ApiResult::Error;
	}

	// Query the content
	// I'm querying `p4 -c <workspace> fstat -T "lbrRev, lbrFile, headRev, depotFile" -Oc //<workspace>/<path>@<workspace>`
	std::string workspace = workspaceName;

	if (workspace.length() == 0)
	{
		return ApiResult::Error;
	}
	
	std::string pattern;

	pattern.append("//");
	pattern.append(workspace);
	pattern.append("/...@");
	pattern.append(workspace);

	TCONST_BYTE_ARRAY args[6];

	args[0] = "-T";
	args[1] = "depotFile, lbrFile, lbrRev, headRev";
	args[2] = "-Oc";
	args[3] = pattern.c_str();

	c.ServerApi().SetArgv(4, (char* const*)args);
	c.ServerApi().SetClient(workspace.c_str());

	// Create 'client object'
	ContentClientUser clientUser(nullptr, recordBuilder, c.GetLogger());

	// Invoke the operation
	// Get the last change from the output!
	c.ServerApi().SetBreak(&c);
	c.ServerApi().Run("fstat", &clientUser);
	c.ServerApi().SetBreak(nullptr);

	int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

	if (errorLevel != 0)
	{
		return ApiResult::Error;
	}

	if (c.IsAborted())
	{
		return ApiResult::Error;
	}

	if (clientUser.m_ErrorsSeen)
	{
		return ApiResult::Error;
	}

	return ApiResult::Success;
}

ApiResult GetWorkspaceNodeFilesInternal(Connection& c, TRAW_STRING_PTR streamPath, TRAW_STRING_PTR workspaceName, TRAW_STRING_PTR workspacePath, TRAW_STRING_PTR fieldSetString, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback)
{
	// Now I know last CL is newer than my safe CL & I need to query all the info I can
	if ((workspaceName == nullptr) || (streamPath == nullptr))
	{
		return ApiResult::Error;
	}

	std::string path = streamPath;

	if (workspacePath != nullptr)
	{
		path.append(workspacePath);
	}

	if ((*path.rbegin() != '/') && (*path.rbegin() != '\\'))
	{
		path.append("/*");
	}
	else
	{
		path.append("*");
	}

	path.append("@");
	path.append(workspaceName);

	// I'm querying `p4 fstat -F "^headAction=delete & ^headAction=move/delete" -T "depotFile, headAction, headType, headRev, headChange, headTime, headModTime" //<stream>/<path>/*@<workspace>` and the field set is given by `fieldSetString`.

	TCONST_BYTE_ARRAY args[7]; // = { "-m", "1", "//path/*" };

	args[0] = "-Ol";
	args[1] = "-F";
	args[2] = "^headAction=delete & ^headAction=move/delete";
	args[3] = "-T";
	args[4] = fieldSetString;

	// TODO: I should distinguish between regular and stream workspaces!!
	args[5] = "--streamviews";
	args[6] = path.c_str();

	c.ServerApi().SetArgv(7, (char* const*)args);

	// Create 'client object'
	ContentClientUser clientUser(handleNodeContentCallback, nullptr, c.GetLogger());

	c.ServerApi().Run("fstat", &clientUser);

	int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

	if (errorLevel != 0)
	{
		return ApiResult::Error;
	}

	return ApiResult::Success;
}

ApiResult GetWorkspaceNodeFiles(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR streamPath, TRAW_STRING_PTR workspaceName, TRAW_STRING_PTR workspacePath, TRAW_STRING_PTR fieldSetString, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Standard);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	ApiResult res = GetWorkspaceNodeFilesInternal(*c, streamPath, workspaceName, workspacePath, fieldSetString, handleNodeContentCallback);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

ApiResult GetWorkspaceNodeDirsInternal(Connection& c, TRAW_STRING_PTR streamPath, TRAW_STRING_PTR workspaceName, TRAW_STRING_PTR workspacePath, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback)
{
	if ((workspaceName == nullptr) || (streamPath == nullptr))
	{
		return ApiResult::Error;
	}

	std::string path = streamPath;

	if (workspacePath != nullptr)
	{
		path.append(workspacePath);
	}

	if ((*path.rbegin() != '/') && (*path.rbegin() != '\\'))
	{
		path.append("/*");
	}
	else
	{
		path.append("*");
	}

	path.append("@");
	path.append(workspaceName);

	// I'm querying `p4 dirs --streamviews //<stream>/<path>/*@<workspace>`
	TCONST_BYTE_ARRAY args[2];

	args[0] = "--streamviews";
	args[1] = path.c_str();

	c.ServerApi().SetArgv(2, (char* const*)args);

	// Create 'client object'
	WorkspaceDirContentClientUser clientUser(handleNodeContentCallback, c.GetLogger());

	c.ServerApi().Run("dirs", &clientUser);

	int errorLevel = clientUser.IsOutputTaggedWithErrorLevel();

	if (errorLevel != 0)
	{
		return ApiResult::Error;
	}

	return ApiResult::Success;
}

ApiResult GetWorkspaceNodeDirs(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR streamPath, TRAW_STRING_PTR workspaceName, TRAW_STRING_PTR workspacePath, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback)
{
	Connection* c = GetContext(handle)->AcquireConnection(server, user, tickets, trustFile, ConnectionContentMode::Tagged);

	if (c == nullptr)
	{
		GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

		return ApiResult::Error;
	}

	ApiResult res = GetWorkspaceNodeDirsInternal(*c, streamPath, workspaceName, workspacePath, handleNodeContentCallback);

	GetContext(handle)->ReleaseConnection(c, res == ApiResult::Success);

	return res;
}

bool FileRecordBuilder::Parse(TRAW_STRING_PTR data)
{
	if (data == nullptr)
	{
		return false;
	}

	if (strstr(data, "depotFile ") == data)
	{
		m_DepotFile = std::string(data + 10);
		m_FileFieldsSeen |= (unsigned int)FileFields::DepotFile;

		return true;
	}
	
	if (strstr(data, "clientFile ") == data)
	{
		m_LogicalPath = std::string(data + 11 + m_LogicalPathPrefix.length());
		m_FileFieldsSeen |= (unsigned int)FileFields::LogicalPath;

		return true;
	}
	
	if (strstr(data, "headAction ") == data)
	{
		if (ToChangeType(data + strlen("headAction "), m_ChangeType) == false)
		{
			return false;
		}

		m_FileFieldsSeen |= (unsigned int)FileFields::HeadAction;

		return true;
	}
	
	if (strstr(data, "headType ") == data)
	{
		StrBuf buf(data + strlen("headType "));
		StrPtr *headTypeVar = &buf;

		FileType::Flags type;

		if (ToSizeInfoType2(*headTypeVar, type) == false)
		{
			// TODO: Log this
			// GetContext(handle)->Log((TRAW_STRING_PTR)"failed to acq connection", LogLevel::Error);

			return false;
		}

		m_SizeType = type;
		m_FileFieldsSeen |= (unsigned int)FileFields::HeadType;

		return true;
	}

	if (strstr(data, "headRev ") == data)
	{
		m_Revision = (unsigned int)strtol(data + strlen("headRev "), nullptr, 10);
		m_FileFieldsSeen |= (unsigned int)FileFields::HeadRev;

		return true;
	}

	if (strstr(data, "headChange ") == data)
	{
		m_Changelist = (unsigned int)strtol(data + strlen("headChange "), nullptr, 10);
		m_FileFieldsSeen |= (unsigned int)FileFields::HeadChange;

		return true;
	}

	if (strstr(data, "headTime ") == data)
	{
		m_HeadTime = (unsigned long long)strtol(data + strlen("headTime "), nullptr, 10);
		m_FileFieldsSeen |= (unsigned int)FileFields::HeadTime;

		return true;
	}
	
	if (strstr(data, "headModTime ") == data)
	{
		m_HeadModTime = (unsigned long long)strtol(data + strlen("headModTime "), nullptr, 10);
		m_FileFieldsSeen |= (unsigned int)FileFields::HeadModTime;

		return true;
	}
	
	if (strstr(data, "fileSize ") == data)
	{
		m_Size = (unsigned long long)strtol(data + strlen("fileSize "), nullptr, 10);
		m_FileFieldsSeen |= (unsigned int)FileFields::FileSize;

		return true;
	}

	if (strstr(data, "lbrFile ") == data)
	{
		m_LibraryFile = std::string(data + strlen("lbrFile "));
		m_FileFieldsSeen |= (unsigned int)FileFields::LibraryPath;

		return true;
	}

	if (strstr(data, "lbrRev ") == data)
	{
		m_LibraryRevision = std::string(data + strlen("lbrRev "));
		m_FileFieldsSeen |= (unsigned int)FileFields::LibraryRevision;

		return true;
	}

	if (strstr(data, "rev ") == data)
	{
		m_Revision = (unsigned int)strtol(data + strlen("rev "), nullptr, 10);
		m_FileFieldsSeen |= (unsigned int)FileFields::HeadRev;

		return true;
	}

	return false;
}
