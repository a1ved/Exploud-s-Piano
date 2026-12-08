// Exploud's Piano v1.0 Preview bootstrap. No third-party runtime or PowerShell needed.
typedef unsigned short wchar_t;
typedef unsigned long DWORD;
typedef int BOOL;
typedef void *HANDLE;
typedef unsigned short WORD;
typedef unsigned char BYTE;
typedef struct { DWORD nLength; void *lpSecurityDescriptor; BOOL bInheritHandle; } SECURITY_ATTRIBUTES;
typedef struct {DWORD cb; wchar_t *lpReserved,*lpDesktop,*lpTitle; DWORD dwX,dwY,dwXSize,dwYSize,dwXCountChars,dwYCountChars,dwFillAttribute,dwFlags; WORD wShowWindow,cbReserved2; BYTE *lpReserved2; HANDLE hStdInput,hStdOutput,hStdError;} STARTUPINFO;
typedef struct { HANDLE hProcess,hThread; DWORD dwProcessId,dwThreadId; } PROCESS_INFORMATION;
#define API __declspec(dllimport)
API DWORD GetTempPathW(DWORD,wchar_t*);
API unsigned int GetTempFileNameW(const wchar_t*,const wchar_t*,unsigned int,wchar_t*);
API BOOL DeleteFileW(const wchar_t*);
API BOOL CreateDirectoryW(const wchar_t*,void*);
API BOOL RemoveDirectoryW(const wchar_t*);
API HANDLE CreateFileW(const wchar_t*,DWORD,DWORD,SECURITY_ATTRIBUTES*,DWORD,DWORD,HANDLE);
API BOOL WriteFile(HANDLE,const void*,DWORD,DWORD*,void*);
API BOOL CloseHandle(HANDLE);
API unsigned int GetWindowsDirectoryW(wchar_t*,unsigned int);
API DWORD GetFileAttributesW(const wchar_t*);
API BOOL CreateProcessW(const wchar_t*,wchar_t*,void*,void*,BOOL,DWORD,void*,const wchar_t*,STARTUPINFO*,PROCESS_INFORMATION*);
API DWORD WaitForSingleObject(HANDLE,DWORD);
API BOOL GetExitCodeProcess(HANDLE,DWORD*);
API void ExitProcess(unsigned int);
API int MessageBoxW(void*,const wchar_t*,const wchar_t*,unsigned int);
#define INVALID ((HANDLE)(long long)-1)
#define CAP 4096
static wchar_t tmp[CAP],dir[CAP],file[CAP],compiler[CAP],app[CAP],logpath[CAP],cmd[CAP],msg[CAP];
static STARTUPINFO si;
static PROCESS_INFORMATION pi;
#include "embedded.h"
static unsigned len(const wchar_t *a){unsigned n=0;while(a[n])n++;return n;}
static void append(wchar_t *a,const wchar_t*b){unsigned n=len(a);while(*b && n<CAP-1)a[n++]=*b++;a[n]=0;}
static void copy(wchar_t *a,const wchar_t*b){a[0]=0;append(a,b);}
static void path(wchar_t *a,const wchar_t*b,const wchar_t*c){copy(a,b);append(a,L"\\");append(a,c);}
static void clear(void *a,unsigned n){volatile unsigned char*p=a;while(n--)*p++=0;}
static void fail(const wchar_t *reason, BOOL showdir){copy(msg,reason);if(showdir){append(msg,L"\n\nBuild files and any compiler log are in:\n");append(msg,dir);}MessageBoxW(0,msg,L"Exploud's Piano - startup error",0x10);ExitProcess(1);}
static BOOL write_source(const struct Source *s){DWORD written=0;path(file,dir,s->name);HANDLE h=CreateFileW(file,0x40000000,0,0,2,0x80,0);if(h==INVALID)return 0;BOOL ok=WriteFile(h,s->data,s->size,&written,0);CloseHandle(h);return ok && written==s->size;}
static void clean(void){for(unsigned i=0;i<sizeof(sources)/sizeof(sources[0]);i++){path(file,dir,sources[i].name);DeleteFileW(file);}DeleteFileW(logpath);DeleteFileW(app);RemoveDirectoryW(dir);}
void entry(void){
 unsigned n=GetWindowsDirectoryW(tmp,CAP);if(!n||n>=CAP)fail(L"Could not locate Windows.",0);
 path(compiler,tmp,L"Microsoft.NET\\Framework64\\v4.0.30319\\csc.exe");
 if(GetFileAttributesW(compiler)==0xffffffffUL)path(compiler,tmp,L"Microsoft.NET\\Framework\\v4.0.30319\\csc.exe");
 if(GetFileAttributesW(compiler)==0xffffffffUL)fail(L"The Windows .NET Framework C# compiler is missing. Enable or repair .NET Framework 4.x in Windows, then try again.",0);
 n=GetTempPathW(CAP,tmp);if(!n||n>=CAP||!GetTempFileNameW(tmp,L"PP6",0,dir))fail(L"Could not create a temporary build folder.",0);
 if(!DeleteFileW(dir)||!CreateDirectoryW(dir,0))fail(L"Could not prepare the temporary build folder.",1);
 for(unsigned i=0;i<sizeof(sources)/sizeof(sources[0]);i++)if(!write_source(&sources[i]))fail(L"Could not extract the embedded application source.",1);
 path(app,dir,L"Explouds-Piano.exe");path(logpath,dir,L"build.log");
 SECURITY_ATTRIBUTES sa;clear(&sa,sizeof(sa));sa.nLength=sizeof(sa);sa.bInheritHandle=1;
 HANDLE log=CreateFileW(logpath,0x40000000,1,&sa,2,0x80,0);if(log==INVALID)fail(L"Could not create compiler log.",1);
 HANDLE nul=CreateFileW(L"NUL",0x80000000,3,&sa,3,0x80,0);if(nul==INVALID){CloseHandle(log);fail(L"Could not prepare compiler input.",1);}
 clear(&si,sizeof(si));si.cb=sizeof(si);si.dwFlags=0x100;si.hStdInput=nul;si.hStdOutput=log;si.hStdError=log;
 copy(cmd,L"\"");append(cmd,compiler);append(cmd,L"\" /nologo /target:winexe /platform:anycpu /optimize+ /win32icon:Explouds-Piano.ico /out:\"Explouds-Piano.exe\" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll ParsecPiano.cs Songs.cs SongUI.cs Sounds.cs Program.cs Playback.cs Transcription.cs PianoRoll.cs LivePerformance.cs SmashUI.cs Appearance.cs NoteEditor.cs SampledTones.cs");
 BOOL ok=CreateProcessW(compiler,cmd,0,0,1,0x08000000,0,dir,&si,&pi);CloseHandle(log);CloseHandle(nul);if(!ok)fail(L"Could not start the Windows C# compiler.",1);
 CloseHandle(pi.hThread);DWORD code=1;WaitForSingleObject(pi.hProcess,0xffffffffUL);GetExitCodeProcess(pi.hProcess,&code);CloseHandle(pi.hProcess);
 if(code||GetFileAttributesW(app)==0xffffffffUL)fail(L"Exploud's Piano could not compile. Open build.log in the folder below for the exact compiler error.",1);
 clear(&si,sizeof(si));si.cb=sizeof(si);copy(cmd,L"\"");append(cmd,app);append(cmd,L"\"");
 if(!CreateProcessW(app,cmd,0,0,0,0,0,dir,&si,&pi))fail(L"The compiled Exploud's Piano application could not start.",1);
 CloseHandle(pi.hThread);WaitForSingleObject(pi.hProcess,0xffffffffUL);CloseHandle(pi.hProcess);clean();ExitProcess(0);
}
