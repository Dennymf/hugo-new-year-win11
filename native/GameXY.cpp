// Standalone compatibility library for the supplied MediaHouse CoreW32DLL.
// The game reads desktop pixels from its existing thread-local mouse callback.
// Translate those points to its 640 by 480 surface with centered 4:3 scaling.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <algorithm>
static HOOKPROC gameMouse=nullptr;

// Preserve taps that begin and end between two polls in the old engine.
// Work only on this game's thread. Do not send mouse messages to Windows.
static DWORD pressedAt=0;
static bool pressed=false;
static UINT_PTR deferred=0;
static MOUSEHOOKSTRUCT releasePoint;
static void CALLBACK releaseTap(HWND,UINT,UINT_PTR id,DWORD){
    if(id && id==deferred){
        KillTimer(nullptr,id);
        deferred=0;
        gameMouse(HC_ACTION,WM_LBUTTONUP,reinterpret_cast<LPARAM>(&releasePoint));
    }
}
// The graphics DLL draws its own arrow/hand and calls the next mouse
// handler (the engine). Both must use exactly the same 640 x 480 point.
static HOOKPROC drawMouse=nullptr;
static thread_local MOUSEHOOKSTRUCT *drawing=nullptr;

static MOUSEHOOKSTRUCT gamePoint(LPARAM data){
    MOUSEHOOKSTRUCT local=*reinterpret_cast<MOUSEHOOKSTRUCT*>(data);
    WINDOWINFO wi={sizeof(wi)};
    if(GetWindowInfo(local.hwnd,&wi)){
        RECT r=wi.rcClient;
        int w=r.right-r.left,h=r.bottom-r.top;
        if(w>0 && h>0){
            int vw=std::min(w,(h*4)/3),vh=std::min(h,(w*3)/4);
            if(vw && vh){
                long x=local.pt.x-r.left-(w-vw)/2;
                long y=local.pt.y-r.top-(h-vh)/2;
                local.pt.x=std::clamp(x*640/vw,0L,639L);
                local.pt.y=std::clamp(y*480/vh,0L,479L);
            }
        }
    }
    return local;
}
static LRESULT CALLBACK drawPointer(int code,WPARAM event,LPARAM data){
    if(code<0 || !data)return drawMouse(code,event,data);
    auto point=gamePoint(data);
    auto previous=drawing;
    drawing=&point;
    LRESULT result=drawMouse(code,event,reinterpret_cast<LPARAM>(&point));
    drawing=previous;
    return result;
}
static LRESULT CALLBACK translate(int code,WPARAM event,LPARAM data){
    if(code!=HC_ACTION || !data)return gameMouse(code,event,data);
    // Windows versions can differ in which copy is passed down the chain.
    // Reuse the point for the same event, never scale an already scaled point.
    MOUSEHOOKSTRUCT local=drawing ? *drawing : gamePoint(data);
    if(event==WM_LBUTTONDOWN || event==WM_LBUTTONDBLCLK){
        if(deferred)releaseTap(nullptr,0,deferred,0);
        event=WM_LBUTTONDOWN;
        pressedAt=GetTickCount();
        pressed=true;
    }else if(event==WM_LBUTTONUP && pressed){
        pressed=false;
        DWORD elapsed=GetTickCount()-pressedAt;
        if(elapsed<70){
            releasePoint=local;
            deferred=SetTimer(nullptr,0,70-elapsed,releaseTap);
            if(deferred)return 0;
        }
    }else if(event==WM_MOUSEMOVE && deferred){
        releasePoint=local;
    }
    return gameMouse(code,event,reinterpret_cast<LPARAM>(&local));
}
extern "C" HHOOK WINAPI GameEvent(int kind,HOOKPROC proc,HINSTANCE instance,DWORD thread){
    if(!proc || thread!=GetCurrentThreadId() || instance!=nullptr ||
        (kind!=WH_KEYBOARD && kind!=WH_MOUSE)){
        SetLastError(ERROR_INVALID_PARAMETER);
        return nullptr;
    }
    if(kind==WH_MOUSE){
        HMODULE graphics=GetModuleHandleW(L"gfxdirx.dll");
        if(graphics && reinterpret_cast<ULONG_PTR>(proc)==reinterpret_cast<ULONG_PTR>(graphics)+0x2FD0){
            drawMouse=proc;
            proc=drawPointer;
        }else{
            gameMouse=proc;
            proc=translate;
        }
    }
    return SetWindowsHookExA(kind,proc,nullptr,thread);
}
#pragma comment(linker,"/EXPORT:SetWindowsHookExA=_GameEvent@16")
#pragma comment(linker,"/EXPORT:CallNextHookEx=USER32.CallNextHookEx")
#pragma comment(linker,"/EXPORT:UnhookWindowsHookEx=USER32.UnhookWindowsHookEx")
#pragma comment(linker,"/EXPORT:PeekMessageA=USER32.PeekMessageA")
#pragma comment(linker,"/EXPORT:KillTimer=USER32.KillTimer")
#pragma comment(linker,"/EXPORT:TranslateMessage=USER32.TranslateMessage")
#pragma comment(linker,"/EXPORT:DispatchMessageA=USER32.DispatchMessageA")
#pragma comment(linker,"/EXPORT:PostQuitMessage=USER32.PostQuitMessage")
#pragma comment(linker,"/EXPORT:SetTimer=USER32.SetTimer")
#pragma comment(linker,"/EXPORT:SetCursor=USER32.SetCursor")
#pragma comment(linker,"/EXPORT:SetForegroundWindow=USER32.SetForegroundWindow")
#pragma comment(linker,"/EXPORT:DestroyWindow=USER32.DestroyWindow")
#pragma comment(linker,"/EXPORT:FindWindowA=USER32.FindWindowA")
#pragma comment(linker,"/EXPORT:ToAscii=USER32.ToAscii")


// Keep the local DirectDraw wrapper's normal translation of window calls.
extern "C" BOOL WINAPI GameRect(HWND h,LPRECT r){return GetWindowRect(h,r);}
extern "C" LONG WINAPI GameLong(HWND h,int n){return GetWindowLongA(h,n);}
extern "C" LONG WINAPI GameSetLong(HWND h,int n,LONG v){return SetWindowLongA(h,n,v);}
extern "C" BOOL WINAPI GamePos(HWND h,HWND prev,int x,int y,int w,int height,UINT flags){
    return SetWindowPos(h,prev,x,y,w,height,flags);
}
#pragma comment(linker,"/EXPORT:GetWindowRect=_GameRect@8")
#pragma comment(linker,"/EXPORT:GetWindowLongA=_GameLong@8")
#pragma comment(linker,"/EXPORT:SetWindowLongA=_GameSetLong@12")
#pragma comment(linker,"/EXPORT:SetWindowPos=_GamePos@28")
#pragma comment(linker,"/EXPORT:DrawTextA=USER32.DrawTextA")
