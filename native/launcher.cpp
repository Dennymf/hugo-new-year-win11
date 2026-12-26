#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <string>
using std::wstring;
int fail(const wstring &message){
    MessageBoxW(nullptr,message.c_str(),L"Кузя • Новый год",MB_OK|MB_ICONWARNING);
    return 1;
}
int WINAPI wWinMain(HINSTANCE,HINSTANCE,PWSTR,int){
    wchar_t file[32768];
    DWORD size=GetModuleFileNameW(nullptr,file,32768);
    if(!size||size==32768)return fail(L"Не удалось определить путь к игре.");
    wstring base(file,size);
    wstring dir=base.substr(0,base.rfind(L'\\'))+L"\\Game";
    for(auto name:{L"Jul99.exe",L"CoreW32DLL.dll",L"gfxdirx.dll",L"Sfx32DirX.dll",L"resource1.res",L"resource2.res",L"filesystem.cnf",L"Machine.cnf",L"GameXY.dll",L"ddraw.dll",L"ddraw.ini"}){
        if(GetFileAttributesW((dir+L"\\"+name).c_str())==INVALID_FILE_ATTRIBUTES)
            return fail(wstring(L"Не найден файл Game\\")+name+L".\nРаспакуй папку игры целиком и запусти ещё раз.");
    }
    HANDLE guard=CreateMutexW(nullptr,FALSE,L"Local\\HugoNY_MediaHouse_2000");
    if(guard && GetLastError()==ERROR_ALREADY_EXISTS)return fail(L"Игра уже запущена. Перейди в её окно через Alt+Tab.");
    wstring exe=dir+L"\\Jul99.exe";
    STARTUPINFOW si={sizeof(si)};
    PROCESS_INFORMATION pi={};
    if(!CreateProcessW(exe.c_str(),nullptr,nullptr,nullptr,FALSE,0,nullptr,dir.c_str(),&si,&pi))
        return fail(L"Ошибка запуска игры. Код Windows "+std::to_wstring(GetLastError()));
    CloseHandle(pi.hThread);
    WaitForSingleObject(pi.hProcess,INFINITE);
    DWORD code=0;
    GetExitCodeProcess(pi.hProcess,&code);
    CloseHandle(pi.hProcess);
    if(guard)CloseHandle(guard);
    if(code>=0x80000000u)return fail(L"Игра завершилась с ошибкой. Код Windows "+std::to_wstring(code));
    return (int)code;
}

