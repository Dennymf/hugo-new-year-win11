// JUL99 imports only five registry operations, all for its own DWORD scores.
// The standalone copy uses the same value names in Game\Scores.ini.
#include <windows.h>
#include <cwchar>
#include <cstdlib>
static int token;
static const HKEY local=reinterpret_cast<HKEY>(&token);
static bool pathToSave(wchar_t (&file)[MAX_PATH]){
    DWORD n=GetModuleFileNameW(nullptr,file,MAX_PATH);
    if(!n||n>=MAX_PATH)return false;
    auto last=wcsrchr(file,L'\\');
    return last && wcscpy_s(last+1,MAX_PATH-(last+1-file),L"Scores.ini")==0;
}
static bool field(LPCSTR name,wchar_t (&key)[128]){
    return name && *name && !strpbrk(name,"\r\n=[]") && MultiByteToWideChar(CP_ACP,0,name,-1,key,128);
}
extern "C" LSTATUS WINAPI OpenScores(HKEY parent,LPCSTR name,DWORD,REGSAM,PHKEY out){
    if(!out||parent!=HKEY_LOCAL_MACHINE||!name||_stricmp(name,"SOFTWARE\\ITE\\JUL99"))return ERROR_FILE_NOT_FOUND;
    *out=local;
    return ERROR_SUCCESS;
}
extern "C" LSTATUS WINAPI CreateScores(HKEY parent,LPCSTR name,DWORD,LPSTR,DWORD,REGSAM mask,LPSECURITY_ATTRIBUTES,PHKEY out,LPDWORD result){
    if(result)*result=REG_OPENED_EXISTING_KEY;
    return OpenScores(parent,name,0,mask,out);
}
extern "C" LSTATUS WINAPI CloseScores(HKEY h){return h==local?ERROR_SUCCESS:ERROR_INVALID_HANDLE;}
extern "C" LSTATUS WINAPI SaveScore(HKEY h,LPCSTR name,DWORD,DWORD type,const BYTE *data,DWORD size){
    wchar_t file[MAX_PATH],key[128],str[16];
    if(h!=local||!field(name,key)||!pathToSave(file)||type!=REG_DWORD||!data||size!=4)return ERROR_INVALID_PARAMETER;
    DWORD value;
    memcpy(&value,data,4);
    _ultow_s(value,str,16,10);
    return WritePrivateProfileStringW(L"JUL99",key,str,file)?ERROR_SUCCESS:ERROR_WRITE_FAULT;
}
extern "C" LSTATUS WINAPI LoadScore(HKEY h,LPCSTR name,LPDWORD,LPDWORD type,LPBYTE data,LPDWORD size){
    wchar_t file[MAX_PATH],key[128],str[32];
    if(h!=local||!field(name,key)||!pathToSave(file)||(data&&!size))return ERROR_INVALID_PARAMETER;
    if(!GetPrivateProfileStringW(L"JUL99",key,L"",str,32,file))return ERROR_FILE_NOT_FOUND;
    wchar_t *end=nullptr;
    DWORD value=wcstoul(str,&end,10);
    if(*end||end==str)return ERROR_INVALID_DATA;
    if(type)*type=REG_DWORD;
    bool tooShort=data&&*size<4;
    if(size)*size=4;
    if(tooShort)return ERROR_MORE_DATA;
    if(data)memcpy(data,&value,4);
    return ERROR_SUCCESS;
}
#pragma comment(linker,"/EXPORT:RegOpenKeyExA=_OpenScores@20")
#pragma comment(linker,"/EXPORT:RegCreateKeyExA=_CreateScores@36")
#pragma comment(linker,"/EXPORT:RegCloseKey=_CloseScores@4")
#pragma comment(linker,"/EXPORT:RegSetValueExA=_SaveScore@24")
#pragma comment(linker,"/EXPORT:RegQueryValueExA=_LoadScore@24")


