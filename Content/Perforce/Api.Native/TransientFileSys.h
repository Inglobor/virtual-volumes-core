#pragma once

#include "Core.h"
#include "GlobalContext.h"
#include "PrintClient.h"

#include <clientapi.h>
#include <gzip.h>
#include <cassert>

class PrintClientUser;


class TransientFileSys : public FileSys
{
private:
	FileSysType m_Type;
	// PrintClientUser* m_Owner = nullptr;

	GlobalContext& m_GlobalContext;
	bool m_Verbose = false;

	T_ModuleApi_ContentCallback m_HandleContent;

	Gzip* m_Decompressor = nullptr;
	char* m_DecompressorBuffer = nullptr;
	bool m_ShouldTreatLineEnds = false;
	bool m_ShouldWriteBom = false;
	unsigned char m_Bom[3] = { (unsigned char) 0xEF, (unsigned char) 0xBB, (unsigned char) 0xBF};

	TRAW_STRING_PTR m_DepotPath;
	TRAW_STRING_PTR m_Tag;

	unsigned long long m_BytesWritten;

public:
	TransientFileSys(FileSysType type, PrintClientUser* owner, T_ModuleApi_ContentCallback handleContent, TRAW_STRING_PTR depotPath, TRAW_STRING_PTR tag);

	virtual ~TransientFileSys();
	virtual void Open(FileOpenMode mode, Error* e) override;
	virtual void Write(TRAW_WRITE_BYTE_PTR buf, int len, Error* e) override;
	virtual int Read(TRAW_READ_BYTE_PTR buf, int len, Error* e) override;

	virtual void	Close(Error* e) override;

	virtual FD_PTR	GetFd() override;
	virtual int	Stat() override;
	virtual P4INT64	StatModTime() override;
	virtual P4INT64	StatAccessTime() override;

	virtual void	Truncate(Error*) override;
	virtual void	Truncate(offL_t, Error*) override;
	virtual void	Unlink(Error* e = 0) override;
	virtual void	Rename(FileSys*, Error*) override;
	virtual void	Chmod(FilePerm, Error*) override;
	virtual void	ChmodTime(Error*) override;

	virtual void	ChmodTimeHP(const DateTimeHighPrecision& /* modTime */, Error* /* e */) override;
	virtual void	SetAttribute(FileSysAttr, Error*) override;

	virtual bool	HasOnlyPerm(FilePerm) override;
	//virtual int	GetFd() override { return -1; }
	virtual int     GetOwner() override;
	virtual offL_t	GetSize() override;
	virtual void	Seek(offL_t, Error*) override;
	virtual offL_t	Tell() override;

	virtual void	MakeLocalTemp(char*) override;
	virtual void	SetDeleteOnClose() override;
	virtual void	ClearDeleteOnClose() override;
	virtual StrArray* ScanDir(Error*) override;

	virtual void	MkDir(const StrPtr&, Error*) override;
	virtual void	PurgeDir(const char*, Error*) override;
	virtual void	RmDir(const StrPtr&, Error*) override;
	virtual int	ReadLine(StrBuf*, Error*) override;

	virtual void StatModTimeHP(DateTimeHighPrecision*) override;

	// Initialize digest

	virtual void	SetDigest(MD5* m) override
	{
		FileSys::SetDigest(m);
	}

	virtual offL_t	Digest(StrBuf* digest, Error* e) override
	{
		return FileSys::Digest(digest, e);
	}
	virtual void	ComputeDigest(
		FileDigestType digType,
		StrBuf* digest,
		Error* e) override
	{
		FileSys::ComputeDigest(digType, digest, e);
	}

private:
	void InvokeContentCallback(TRAW_WRITE_BYTE_PTR buf, int len)
	{
		if (len > 0)
		{
			m_HandleContent(buf, len, m_ShouldTreatLineEnds, m_BytesWritten == 0);
			m_BytesWritten += len;
		}
	}
};
