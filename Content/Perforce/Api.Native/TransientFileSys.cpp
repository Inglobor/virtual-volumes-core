#include "TransientFileSys.h"

TransientFileSys::TransientFileSys(FileSysType type, PrintClientUser* owner, T_ModuleApi_ContentCallback handleContent, TRAW_STRING_PTR depotPath, TRAW_STRING_PTR tag) :
	m_GlobalContext(owner->GetGlobalContext()),
	m_Verbose(owner->m_Verbose),
	m_DepotPath(depotPath),
	m_Tag(tag)
{
	m_Type = type;

	m_HandleContent = handleContent;

	this->type = type;

	// TODO: This should be driven by platform/client settings, too!!!
	m_ShouldTreatLineEnds = (((m_Type & FST_MASK) == FST_TEXT) || ((m_Type & FST_MASK) == FST_UTF8));
	m_ShouldWriteBom = ((m_Type & FST_MASK) == FST_UTF8);

	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "Creating file '%s', type %x, tag '%s' (%p, %p)", m_DepotPath, type, m_Tag, this, &m_GlobalContext);
}

void TransientFileSys::Open(FileOpenMode, Error*)
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', Open (%p, %p)", m_DepotPath, this, &m_GlobalContext);

	if ((this->type & FST_C_MASK) == FST_C_GUNZIP)
	{
		this->m_Decompressor = new Gzip();

		m_DecompressorBuffer = new char[64 * 1024];
		m_Decompressor->os = m_DecompressorBuffer;
		m_Decompressor->oe = m_DecompressorBuffer + sizeof(m_DecompressorBuffer);
	}

	return;
}

void TransientFileSys::Write(TRAW_WRITE_BYTE_PTR buf, int len, Error* e)
{
	if (m_Verbose)
	{
		m_GlobalContext.Log(LogLevel::Info, "Writing compressed content, %d bytes (%p, %p)", len, this, &m_GlobalContext);
	}

	if (m_ShouldWriteBom)
	{
		m_ShouldWriteBom = false;
		InvokeContentCallback((TRAW_WRITE_BYTE_PTR) m_Bom, 3);
	}

	if (this->m_Decompressor == nullptr)
	{
		InvokeContentCallback(buf, len);
	}
	else
	{
		m_Decompressor->is = buf;
		m_Decompressor->ie = buf + len;

		for (;;)
		{
			if (m_Decompressor->OutputFull())
			{
				InvokeContentCallback(m_DecompressorBuffer, (int)(m_Decompressor->os - m_DecompressorBuffer));

				m_Decompressor->os = m_DecompressorBuffer;
			}

			if (e->Test() || !m_Decompressor->Uncompress(e) || m_Decompressor->InputEmpty())
			{
				break;
			}
		}
	}
	// File::
	// FileSys::Write(buf, len, e);

	return;
}

void TransientFileSys::Close(Error*)
{
	if (m_Verbose)
	{
		m_GlobalContext.Log(LogLevel::Warning, "Closing transient file");
	}

	if (this->m_Decompressor != nullptr)
	{
		InvokeContentCallback(m_DecompressorBuffer, (int)(m_Decompressor->os - m_DecompressorBuffer));
	}
}

int	TransientFileSys::Read(TRAW_READ_BYTE_PTR buf, int len, Error*)
{
	TRAW_READ_BYTE_PTR localBuf = buf;
	int localLen = len;

	if ((localLen) > 0 && (localLen < 1024 * 1024))
	{
		// TRACE!
	}

	UNUSED_VARIABLE(localBuf);

	return 0;
}

////////////

TransientFileSys::~TransientFileSys()
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "Destructing file '%s'", m_DepotPath);

	delete this->m_Decompressor;
	this->m_Decompressor = nullptr;

	delete[] m_DecompressorBuffer;
	m_DecompressorBuffer = nullptr;
}

FD_PTR	TransientFileSys::GetFd()
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', GetFd", m_DepotPath);

	// Assuming this is healthy
	return FD_INIT;
}

int	TransientFileSys::Stat()
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', Stat", m_DepotPath);

	return 0;
}

P4INT64 TransientFileSys::StatModTime()
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', StatModTime", m_DepotPath);

	return 0;
}

P4INT64 TransientFileSys::StatAccessTime()
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', StatAccessTime", m_DepotPath);

	return 0;
}

void	TransientFileSys::Truncate(Error*)
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', Truncate", m_DepotPath);
}

void	TransientFileSys::Truncate(offL_t, Error*)
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', Truncate(2)", m_DepotPath);
}

void	TransientFileSys::Unlink(Error* e)
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', Unlink", m_DepotPath);

	UNUSED_VARIABLE(e);
}

void	TransientFileSys::Rename(FileSys*, Error*)
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', Rename", m_DepotPath);
}

void	TransientFileSys::Chmod(FilePerm, Error*)
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', Chmod", m_DepotPath);
}

void	TransientFileSys::ChmodTime(Error*)
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', ChmodTime", m_DepotPath);
}

void	TransientFileSys::ChmodTimeHP(const DateTimeHighPrecision& /* modTime */, Error* /* e */)
{
}

void	TransientFileSys::SetAttribute(FileSysAttr, Error*)
{
}

bool	TransientFileSys::HasOnlyPerm(FilePerm)
{
	return false;
}

int     TransientFileSys::GetOwner()
{
	return 0;
}

offL_t	TransientFileSys::GetSize()
{
	return 0;
}

void	TransientFileSys::Seek(offL_t, Error*)
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', Seek", m_DepotPath);
	/*assert(false);*/
}
offL_t	TransientFileSys::Tell()
{
	m_GlobalContext.Log(m_Verbose ? LogLevel::Warning : LogLevel::Verbose, "TFS: '%s', Tell", m_DepotPath);

	/*assert(false);*/ return 0;
}

void	TransientFileSys::MakeLocalTemp(char*)
{
}
void	TransientFileSys::SetDeleteOnClose()
{
}
void	TransientFileSys::ClearDeleteOnClose()
{
}
StrArray* TransientFileSys::ScanDir(Error*)
{
	return nullptr;
}

void	TransientFileSys::MkDir(const StrPtr&, Error*)
{
}
void	TransientFileSys::PurgeDir(const char*, Error*)
{
}
void	TransientFileSys::RmDir(const StrPtr&, Error*)
{
}
int	TransientFileSys::ReadLine(StrBuf*, Error*)
{
	return 0;
}

void TransientFileSys::StatModTimeHP(DateTimeHighPrecision*)
{
}
