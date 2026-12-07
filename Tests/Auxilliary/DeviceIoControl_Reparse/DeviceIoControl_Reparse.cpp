// DeviceIoControl_Reparse.cpp : This file contains the 'main' function. Program execution begins and ends there.
//

#include <windows.h>
//#include <ntifs.h>

int main()
{
    wchar_t const* const path = L"C:\\test\\Main";
    //wchar_t const* const path = L"C:\\mnt-d";
    HANDLE h = CreateFileW(path,
        FILE_READ_ATTRIBUTES | FILE_WRITE_ATTRIBUTES, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL,
        OPEN_EXISTING, FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OPEN_REPARSE_POINT, NULL);

    char buffer[2048];
    DWORD bytesReturned = 0;

    BOOL res = DeviceIoControl(h, 0x900a8, NULL, 0,
        buffer, sizeof(buffer), &bytesReturned, nullptr);

    DWORD le = GetLastError();

    char buffer2[2048];
    wchar_t* volumeName = (wchar_t*)(buffer + 16 + 14);
    USHORT VolumeNameLength = (USHORT)lstrlenW(volumeName);

    wchar_t const* const prefix = L"\\??";

    memcpy_s(buffer2, 2048, buffer, 2048);
    memcpy_s(buffer2 + 16, 2048, prefix, 6);
    memcpy_s(buffer2 + 16 + 6, 2048, volumeName, VolumeNameLength * 2);
    *(buffer2 + 16 + 6 + VolumeNameLength * 2) = 0;
    *(buffer2 + 16 + 6 + VolumeNameLength * 2 + 1) = 0;

    memcpy_s(buffer2 + 16 + 14 + VolumeNameLength * 2 + 2, 2048, prefix, 6);
    memcpy_s(buffer2 + 16 + 16 + VolumeNameLength * 2 + 6, 2048, volumeName, VolumeNameLength * 2);
    *(buffer2 + 16 + 16 + 6 + VolumeNameLength * 4) = 0;
    *(buffer2 + 16 + 16 + 6 + VolumeNameLength * 4 + 1) = 0;

    BOOL res2 = DeviceIoControl(h, FSCTL_SET_REPARSE_POINT, buffer2, bytesReturned,
        nullptr, 0, &bytesReturned, nullptr);

    le = GetLastError();

    CloseHandle(h);

    return 0;
}

// Run program: Ctrl + F5 or Debug > Start Without Debugging menu
// Debug program: F5 or Debug > Start Debugging menu

// Tips for Getting Started: 
//   1. Use the Solution Explorer window to add/manage files
//   2. Use the Team Explorer window to connect to source control
//   3. Use the Output window to see build output and other messages
//   4. Use the Error List window to view errors
//   5. Go to Project > Add New Item to create new code files, or Project > Add Existing Item to add existing code files to the project
//   6. In the future, to open this project again, go to File > Open > Project and select the .sln file
