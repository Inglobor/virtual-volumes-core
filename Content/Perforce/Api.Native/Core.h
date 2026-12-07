#pragma once

#include "Platform.h"
#include "TimeOutHandlingMode.h"

#include <climits>
#include <string>

class StrDict;

enum class ApiResult : unsigned int
{
	Success = 0,
	Error = 1,
	ContextNotFound = 2,
};

enum class PrintLineEndingFormat : unsigned int
{
	Implicit = 0,
	Unix = 1,
	Windows = 2,
	Mac = 3
};

enum class RequestScope : unsigned int
{
	File = 0,
	Directory = 1,
	SubTree = 2,
	Stream = 3,
};

extern "C"
{
	struct TimeOutConfiguration
	{
	public:
		unsigned long long m_InUseSoftTimeOut = ULLONG_MAX;
		unsigned long long m_InUseHardTimeOut = ULLONG_MAX;
		unsigned long long m_IdleSoftTimeOut = ULLONG_MAX;
		unsigned long long m_IdleHardTimeOut = ULLONG_MAX;
	};

	typedef void(*T_ModuleApi_TraceCallback)(TRAW_STRING_PTR message, unsigned int severity);
	typedef void(*T_ModuleApi_ContentCallback)(TRAW_WRITE_BYTE_PTR buffer, int length, int isTextual, int writeFromBeginning);
	typedef ApiResult(*T_ModuleApi_StandardOutputCallback)(TRAW_STRING_PTR content, unsigned int* changelist);
	typedef void(*T_ModuleApi_Standard1OutputCallback)(TRAW_STRING_PTR content);

	typedef void(*T_ModuleApi_WorkspaceFileRecordCallback)(TRAW_STRING_PTR depotPath, TRAW_STRING_PTR logicalPath, unsigned int logicalPathOffset, unsigned int action, unsigned int fileType, unsigned int revision, unsigned int changeList, unsigned long long clTime, unsigned long long modTime, unsigned long long fileSize);
	typedef void(*T_ModuleApi_DepotFileRecordCallback)(TRAW_STRING_PTR depotSubPath, unsigned int action, unsigned int fileType, unsigned int revision, unsigned int changeList, unsigned long long clTime, unsigned long long modTime, unsigned long long fileSize);

	/// <summary>
	/// Callback for reporting stream files.
	/// </summary>
	/// <param name="streamPath">Logical file path within the stream (= stream-relative).</param>
	/// <param name="depotPath">Full file path in P4.</param>
	typedef void(*T_ModuleApi_StreamFileRecordCallback)(TRAW_STRING_PTR streamPath, TRAW_STRING_PTR depotPath, unsigned int action, unsigned int fileType, unsigned int revision, unsigned int changeList, unsigned long long clTime, unsigned long long modTime, unsigned long long fileSize);

	typedef void(*T_ModuleApi_DepotDirRecordCallback)(TRAW_STRING_PTR streamSubPath, TRAW_STRING_PTR depotPath);
	typedef void(*T_ModuleApi_LibraryFileRecordCallback)(TRAW_STRING_PTR depotSubPath, TRAW_STRING_PTR libraryPath, TRAW_STRING_PTR libraryRevision);
	typedef void(*T_ModuleApi_WorkspaceLibraryFileRecordCallback)(TRAW_STRING_PTR depotPath, unsigned int revision, TRAW_STRING_PTR libraryPath, TRAW_STRING_PTR libraryRevision);

	typedef void(*T_ModuleApi_DepotFileSizeRecordCallback)(TRAW_STRING_PTR depotPath, unsigned int revision, unsigned long long fileSize);

	// Dummy just to have the Dll loaded.
	API_EXPORT ApiResult PreInitialize();
	API_EXPORT ApiResult Initialize(THANDLE_TYPE *handle, T_ModuleApi_TraceCallback handleTraceMessage, int debugLevel);
	API_EXPORT ApiResult Finalize(THANDLE_TYPE handle);
	API_EXPORT ApiResult Tick(THANDLE_TYPE handle, unsigned long long timestamp);
	API_EXPORT ApiResult ConfigureTimeoutBehavior(THANDLE_TYPE handle, TimeOutConfiguration& timeOutConfiguration);

	API_EXPORT ApiResult PrintFile(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, int changelist, T_ModuleApi_ContentCallback handleContent, PrintLineEndingFormat lineEndFormat);
	API_EXPORT ApiResult PrintFileByRevision(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, unsigned long long fileRevision, bool isShelve, T_ModuleApi_ContentCallback handleContent, bool streamFullFile, unsigned long long offset, unsigned long long length, PrintLineEndingFormat lineEndFormat, bool verbose);
	API_EXPORT ApiResult PrintFileToPath(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, int changelist, TRAW_STRING_PTR localPath);

	API_EXPORT ApiResult GetNodeContent(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, TRAW_STRING_PTR fieldString, int targetChangelist, int safeChangelist, int* actualChangelist, T_ModuleApi_StandardOutputCallback handleContentCallback, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback);
	API_EXPORT ApiResult GetStreamNodeDirs(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, int targetChangelist, T_ModuleApi_DepotDirRecordCallback contentCallback, T_ModuleApi_IsCancelledCallback cancellationCallback);
	API_EXPORT ApiResult GetStreamNodeFiles(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, int targetChangelist, T_ModuleApi_StreamFileRecordCallback handleNodeContentCallback, T_ModuleApi_IsCancelledCallback cancellationCallback);
	API_EXPORT ApiResult GetStreamNodeLastChangelist(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, int targetChangelist, int* actualChangelist);
	
	API_EXPORT ApiResult GetStreamTreeContent(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, int targetChangelist, TRAW_STRING_PTR fieldSetString, T_ModuleApi_StreamFileRecordCallback handleNodeContentCallback, T_ModuleApi_IsCancelledCallback cancellationCallback);

	API_EXPORT ApiResult GetTreeContent(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, bool isStream, int targetChangelist, TRAW_STRING_PTR fieldSetString, T_ModuleApi_DepotFileRecordCallback handleNodeContentCallback, T_ModuleApi_IsCancelledCallback cancellationCallback);
	API_EXPORT ApiResult GetShelveContent(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, int shelveNumber, TRAW_STRING_PTR fieldSetString, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback);

	API_EXPORT ApiResult GetStream(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR streamPath, int revision, T_ModuleApi_StandardOutputCallback onBufferReadyInst);
	API_EXPORT ApiResult GetShelve(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, int revision, T_ModuleApi_StandardOutputCallback contentCallback);
	API_EXPORT ApiResult GetWorkspaceContent(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR workspace, TRAW_STRING_PTR prefix, TRAW_STRING_PTR fieldSetString, T_ModuleApi_WorkspaceFileRecordCallback handleNodeContentCallback, T_ModuleApi_IsCancelledCallback cancellationCallback);
	API_EXPORT ApiResult PrintWorkspace(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR workspaceName, TRAW_STRING_PTR format, bool tagged, T_ModuleApi_Standard1OutputCallback callback);
	API_EXPORT ApiResult GetWorkspaceNodeFiles(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR streamPath, TRAW_STRING_PTR workspaceName, TRAW_STRING_PTR workspacePath, TRAW_STRING_PTR fieldSetString, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback);
	API_EXPORT ApiResult GetWorkspaceNodeDirs(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR streamPath, TRAW_STRING_PTR workspaceName, TRAW_STRING_PTR workspacePath, T_ModuleApi_Standard1OutputCallback handleNodeContentCallback);

	API_EXPORT ApiResult CreateStreamWorkspace(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, TRAW_STRING_PTR workspaceName);
	API_EXPORT ApiResult CreateWorkspace(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR depotPath, TRAW_STRING_PTR workspaceName);

	API_EXPORT ApiResult DestroyWorkspace(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR workspaceName);
	API_EXPORT ApiResult SyncWorkspaceOnServer(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR workspaceName, unsigned long revision, T_ModuleApi_Standard1OutputCallback callback);

	API_EXPORT ApiResult GetWorkspaceSizes(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR workspaceName, int revision, T_ModuleApi_DepotFileSizeRecordCallback contentCallback, T_ModuleApi_IsCancelledCallback cancellationCallback);

	API_EXPORT ApiResult GetPathKeys(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, RequestScope scope, TRAW_STRING_PTR depotPath, int targetChangelist, T_ModuleApi_LibraryFileRecordCallback handleLibraryFileRecordCallback);
	API_EXPORT ApiResult GetWorkspaceKeys(THANDLE_TYPE handle, TRAW_STRING_PTR server, TRAW_STRING_PTR user, TRAW_STRING_PTR tickets, TRAW_STRING_PTR trustFile, TRAW_STRING_PTR workspaceName, T_ModuleApi_WorkspaceLibraryFileRecordCallback handleLibraryFileRecordCallback);
}

enum class FileFields: unsigned int
{
	None = 0,
	DepotFile = 1,
	HeadAction = 2,
	HeadType = 4,
	HeadRev = 8,
	HeadChange = 16,
	HeadTime = 32,
	HeadModTime = 64,
	FileSize = 128,
	LogicalPath = 256,
	LibraryPath =		0b001000000000,
	LibraryRevision =	0b010000000000,
	StreamFile =		0b100000000000,

	AllDeletedFileFields = DepotFile | HeadAction | HeadType | HeadRev | HeadChange | HeadTime | HeadModTime,
	AllFields = AllDeletedFileFields | FileSize,
	AllDeletedWorkspaceFileFields = AllDeletedFileFields | LogicalPath,
	AllWorkspaceFileFields = AllDeletedWorkspaceFileFields | FileSize,
};

enum class ChangeType
{
	Unknown = 0,
	Add = 1,
	Update = 2,
	Delete = 3
};

enum class SizeInfoType
{
	Text = 0,
	Binary = 1,
};

namespace FileType
{
	enum Flags: unsigned int
	{
		Undefined = 0,
		Text = 1,
		Binary = 2,
		Symlink = 3,
		Apple = 4,
		Resource = 5,
		Unicode = 6,
		Utf16 = 7,
		Utf8 = 8,

		LocalModTime = 0x10,
		Writeable = 0x20,
		Executable = 0x40,
		Exclusive = 0x80,
		ExpandRCSs = 0x100,
		LimitedExpandRCSs = 0x200,

		Compress = 0x400,
		Delta = 0x800,
		Full = 0x1000,
	};
}

class FileRecordBuilder
{
protected:
	std::string m_LogicalPathPrefix;

	unsigned int m_FileFieldsSeen = (unsigned int) FileFields::None;

	std::string m_DepotFile;
	std::string m_LogicalPath;

	std::string m_LibraryFile;
	std::string m_LibraryRevision;

	ChangeType m_ChangeType;
	FileType::Flags m_SizeType;

	unsigned int m_Revision;
	unsigned int m_Changelist;
	unsigned long long m_HeadTime;
	unsigned long long m_HeadModTime;
	unsigned long long m_Size;

public:
	FileRecordBuilder(std::string logicalPathPrefix):
		m_LogicalPathPrefix(logicalPathPrefix)
	{
	}

	virtual ~FileRecordBuilder()
	{
	}

	virtual bool HandlesStat()
	{
		return false;
	}

	virtual void HandleStat(StrDict*)
	{
	}

	void Reset()
	{
		m_FileFieldsSeen = (unsigned int) FileFields::None;
	}

	virtual bool Parse(TRAW_STRING_PTR data);
};
