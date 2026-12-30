#include <windows.h>
#include <shlobj.h>
#include <commdlg.h>
#include <stdio.h>
#include <stdint.h>
#include <wchar.h>
#include <stdarg.h>
#include <string.h>
#include "puff.h"
typedef unsigned char byte_t;
typedef uint32_t U;
#define N 1024
static wchar_t base[N];
static char report[65536];
static size_t used;
static int skeleton,paps,failed;
static U u32(const byte_t *p){U v;memcpy(&v,p,4);return v;}
static U u16(const byte_t *p){return p[0]+256u*p[1];}
static void logline(const char *fmt,...){
 if(used>=sizeof report-100)return;
 va_list va;va_start(va,fmt);
 int n=vsnprintf(report+used,sizeof report-used,fmt,va);va_end(va);
 if(n>0 && (size_t)n<sizeof report-used)used+=n;
}
#include "compare.h"
static U hash(const char *s){
 U c=~0u;
 while(*s){c^=(unsigned char)*s++;for(int i=0;i<8;i++)c=(c>>1)^((c&1)?0xedb88320u:0);}
 return c;
}
static int readat(FILE *f,long long off,void *buf,size_t n){
 return !_fseeki64(f,off,SEEK_SET)&&fread(buf,1,n,f)==n;
}
static FILE *archive(const wchar_t *suffix){
 wchar_t path[N+64];
 swprintf(path,N+64,L"%ls\\sqpack\\ffxiv\\040000.win32.%ls",base,suffix);
 return _wfopen(path,L"rb");
}
static int unpack(U loc,byte_t *out,U *length){
 if(!loc||(loc&1))return 0;
 wchar_t ext[8];swprintf(ext,8,L"dat%u",(loc>>1)&7);
 FILE *fp=archive(ext);if(!fp)return 0;
 long long pos=(long long)(loc&~15u)*8;
 byte_t h[24],entry[8],bh[16],packed[32768];
 int ok=0;
 if(!readat(fp,pos,h,24)||u32(h+4)!=2)goto done;
 U size=u32(h),total=u32(h+8),count=u32(h+20),n=0;
 if(!count||count>4096||size<24+8*count||size>65536||total<16||total>16777216)goto done;
 for(U i=0;i<count && n<65536;i++){
  if(!readat(fp,pos+24+8*i,entry,8))goto done;
  long long off=pos+size+u32(entry);
  if(!readat(fp,off,bh,16)||u32(bh)!=16)goto done;
  U c=u32(bh+8),raw=u32(bh+12);
  if(!raw||raw>32768||raw>total-n||raw!=u16(entry+6))goto done;
  if(c==32000){if(!readat(fp,off+16,out+n,raw))goto done;}
  else{
   if(!c||c>sizeof packed||!readat(fp,off+16,packed,c))goto done;
   unsigned long in=c,dest=raw;
   if(puff(out+n,&dest,packed,&in)||dest!=raw)goto done;
  }
  n+=raw;
 }
 if(n<total&&n<65536)goto done;
 *length=n;ok=1;
done:fclose(fp);return ok;
}
static void format(const byte_t *p,U n){
 if(n<8){logline("unavailable");return;}
 logline("signature %08X %08X",u32(p),u32(p+4));
 for(U i=0;i+8<=n && i<512;i++){
  if(!memcmp(p+i,"hk_20",5)||!memcmp(p+i,"hk_201",6)){
   logline(" version ");
   for(U j=i;j<n&&j<i+24;j++){
    char c=p[j];if(!((c>='0'&&c<='9')||c=='h'||c=='k'||c=='_'||c=='.'||c=='-'||c=='r'))break;
    logline("%c",c);
   }break;
  }
 }
}
static void inspect(U loc,U file,int sk,const char *folder){
 static byte_t buf[98304];U n=0;
 if(!unpack(loc,buf,&n)){failed++;return;}
 if(sk){
  if(u32(buf)!=0x736b6c62){failed++;return;}
  U ver=u32(buf+4),off=ver>=0x31333030?u32(buf+12):u16(buf+10);
  if(off<12||off>n-8){failed++;return;}
  skeleton=1; logline("SKLB version %08X, payload at %u, ",ver,off);format(buf+off,n-off);
  describeRig(buf+off,n-off);return;
 }
 if(n<26||memcmp(buf,"pap ",4))return;
 U count=u16(buf+8),info=u32(buf+14),hk=u32(buf+18),timeline=u32(buf+22);
 if(!count||count>MAX_CLIPS||info!=26||hk>n-8||hk<26+40*count||timeline<hk+8||timeline>16777216){failed++;return;}
 const char *known[]={"monster","base","move","idle","walk","run","normal","mount","resident","common","battle","wait","emote","minion","stand","default","bt_common","etc","action","jump","turn","sit","sprint"};
 char label[48];snprintf(label,sizeof label,"hash-%08X",file);
 for(size_t i=0;i<sizeof known/sizeof *known;i++){
  char candidate[48];snprintf(candidate,sizeof candidate,"%s.pap",known[i]);
  if(hash(candidate)==file)strcpy(label,candidate);
 }
 paps++;logline("\r\n%s/%s | version %08X model %u type %u variant %u | clips %u info %u Havok %u timeline %u | ",folder,label,u32(buf+4),u16(buf+10),buf[12],buf[13],count,info,hk,timeline);
 int rev=revision(buf+hk,n-hk);
 format(buf+hk,n-hk);logline(" | tag revision %d\r\n",rev);
 if(!strcmp(folder,"bt_common/resident")&&file==hash("monster.pap")){
  current->resident++;
  if(current->resident==1&&u16(buf+10)==current->model&&u32(buf+4)==0x20001){
   current->clips=count;current->papRev=rev;
   memcpy(current->rows,buf+info,count*40);
  }else{
   current->clips=0;current->papRev=0;
   logline("Unexpected resident package. Comparison unavailable.\r\n");
  }
 }
 for(U i=0;i<count;i++){
  const byte_t *p=buf+26+40*i;char name[33]={0};
  for(int j=0;j<32&&p[j];j++){char c=p[j];name[j]=(c>='a'&&c<='z')||(c>='A'&&c<='Z')||(c>='0'&&c<='9')||strchr("_-./",c)?c:'?';}
  logline("  %s type %u track %d face %u\r\n",name,u16(p+32),(int16_t)u16(p+34),u32(p+36));
 }
}
static int scanOne(U model){
 current->model=model;
 skeleton=paps=failed=0;
 logline("\r\n%s m%u\r\n",model==8007?"Tiny Rat":"Royal Hound",model);
 FILE *f=archive(L"index");if(!f)return 0;
 byte_t h[24];int ok=0;
 if(!readat(f,0,h,24)||memcmp(h,"SqPack",6)||u32(h+12)>65536)goto done;
 if(!readat(f,u32(h+12),h,24))goto done;
 U start=u32(h+8),len=u32(h+12);
 if(!len||len%16||len>256*1024*1024||_fseeki64(f,start,SEEK_SET))goto done;
 const char *dirs[]={"bt_common/resident","bt_common","bt_common/normal","bt_common/move","bt_common/emote","bt_common/action","bt_common/idle","bt_common/other","bt_common/mon","resident","common","base","move","bt_common/event","bt_common/ability","bt_common/battle","bt_common/pose","bt_common/loop","bt_common/adjust","bt_common/turn"};
 enum {K=sizeof dirs/sizeof *dirs};U folders[K];
 for(int i=0;i<K;i++){char path[160];snprintf(path,sizeof path,"chara/monster/m%u/animation/a0001/%s",model,dirs[i]);folders[i]=hash(path);}
 char path[96];
 snprintf(path,sizeof path,"chara/monster/m%u/skeleton/base/b0001",model);
 U s=hash(path);
 snprintf(path,sizeof path,"skl_m%ub0001.sklb",model);
 U name=hash(path);
 static byte_t block[65536];int hits=0;
 while(len){
  U amount=len>sizeof block?sizeof block:len;
  if(fread(block,1,amount,f)!=amount)goto done;
  len-=amount;
  for(U i=0;i<amount;i+=16){
   byte_t *p=block+i;U dir=u32(p+4),key=u32(p);
   if(dir==s&&key==name&&!skeleton)inspect(u32(p+8),key,1,"");
   if(hits>=256)continue;
   for(int k=0;k<K;k++)if(dir==folders[k]){hits++;inspect(u32(p+8),key,0,dirs[k]);break;}
  }
 }
 logline("\r\nSkeleton %s | animation packages %d | candidate entries %d | unreadable %d\r\n",skeleton?"found":"not found",paps,hits,failed);
 if(hits>=256||used>=sizeof report-100)logline("Limit reached.\r\n");
 ok=1;
done:fclose(f);return ok;
}
static int scan(void){
 used=0;memset(results,0,sizeof results);
 logline("Rafi Check 2.0 | Windows | metadata only | tag revision 0 = unknown\r\n");
 for(int i=0;i<2;i++){
  current=results+i;
  if(!scanOne(i?8504:8007))return 0;
 }
 compare();return 1;
}
static int exists(void){
 FILE *f=archive(L"index");if(!f)return 0;fclose(f);return 1;
}
static int steam(const wchar_t *root){
 if(wcslen(root)>N-128)return 0;
 swprintf(base,N,L"%ls\\steamapps\\common\\FINAL FANTASY XIV Online\\game",root);
 if(exists())return 1;
 swprintf(base,N,L"%ls\\steamapps\\common\\FINAL FANTASY XIV - A Realm Reborn\\game",root);
 return exists();
}
static int findgame(void){
 wchar_t path[N];DWORD bytes=sizeof path;
 if(RegGetValueW(HKEY_CURRENT_USER,L"Software\\Valve\\Steam",L"SteamPath",RRF_RT_REG_SZ,NULL,path,&bytes)==ERROR_SUCCESS&&wcslen(path)<N-64){
  if(steam(path))return 1;
  wcscat(path,L"\\steamapps\\libraryfolders.vdf");
  FILE *fp=_wfopen(path,L"rb");
  if(fp){
   char line[4096];
   for(int i=0;i<4096&&fgets(line,sizeof line,fp);i++){
    char *key=strstr(line,"\"path\"");if(!key)continue;
    char *v=strchr(key+6,'"');if(!v)continue;
    char *end=strchr(++v,'"');if(!end)continue;*end=0;
    char *dest=v;
    for(char *q=v;*q;q++){if(*q=='\\'&&q[1]=='\\')q++;*dest++=*q;}*dest=0;
    if(MultiByteToWideChar(CP_UTF8,MB_ERR_INVALID_CHARS,v,-1,path,N)&&path[1]==':'&&steam(path)){fclose(fp);return 1;}
   }fclose(fp);
  }
 }
 const wchar_t *locations[]={L"Program Files (x86)\\SquareEnix\\FINAL FANTASY XIV - A Realm Reborn",L"Program Files\\SquareEnix\\FINAL FANTASY XIV - A Realm Reborn",L"SquareEnix\\FINAL FANTASY XIV - A Realm Reborn",L"Games\\FINAL FANTASY XIV - A Realm Reborn",L"Games\\FINAL FANTASY XIV Online",L"FINAL FANTASY XIV Online",L"FINAL FANTASY XIV - A Realm Reborn",L"Program Files (x86)\\Steam\\steamapps\\common\\FINAL FANTASY XIV Online",L"SteamLibrary\\steamapps\\common\\FINAL FANTASY XIV Online"};
 DWORD drives=GetLogicalDrives();
 for(int i=2;i<26;i++)if(drives&(1u<<i)){
  wchar_t root[]={L'A'+i,':','\\',0};if(GetDriveTypeW(root)!=DRIVE_FIXED)continue;
  for(size_t j=0;j<sizeof locations/sizeof *locations;j++){
   swprintf(base,N,L"%ls%ls\\game",root,locations[j]);if(exists())return 1;
  }
 }
 return 0;
}
static int pick(void){
 wchar_t path[N]={0};OPENFILENAMEW dialog={0};
 dialog.lStructSize=sizeof dialog;dialog.lpstrFile=path;dialog.nMaxFile=N;
 dialog.lpstrTitle=L"Rafi Check - Select ffxiv_dx11.exe in the game folder, or ffxivboot.exe in boot";
 dialog.lpstrFilter=L"FFXIV game or launcher\0ffxiv_dx11.exe;ffxiv.exe;ffxivboot.exe;ffxivboot64.exe;ffxivlauncher.exe;ffxivlauncher64.exe\0\0";
 dialog.Flags=OFN_FILEMUSTEXIST|OFN_NOCHANGEDIR|OFN_PATHMUSTEXIST;
 if(!GetOpenFileNameW(&dialog))return 0;
 wchar_t *sep=wcsrchr(path,'\\');if(!sep)return 0;*sep=0;
 wcscpy(base,path);if(exists())return 1;
 sep=wcsrchr(path,'\\');if(sep&&wcslen(path)<N-8){wcscpy(sep,L"\\game");wcscpy(base,path);if(exists())return 1;}
 return -1;
}
static int save(wchar_t *path){
 wchar_t desktop[MAX_PATH];
 if(FAILED(SHGetFolderPathW(NULL,CSIDL_DESKTOPDIRECTORY,NULL,0,desktop)))return 0;
 for(int i=1;i<=99;i++){
  if(i==1)swprintf(path,N,L"%ls\\Rafi-Check-v2.txt",desktop);
  else swprintf(path,N,L"%ls\\Rafi-Check-v2-%d.txt",desktop,i);
  HANDLE f=CreateFileW(path,GENERIC_WRITE,0,NULL,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,NULL);
  if(f==INVALID_HANDLE_VALUE){if(GetLastError()==ERROR_FILE_EXISTS)continue;return 0;}
  DWORD wrote=0;BOOL ok=WriteFile(f,report,(DWORD)used,&wrote,NULL);CloseHandle(f);return ok&&wrote==used;
 }
 return 0;
}
static int message(const wchar_t *text,UINT style){return MessageBoxW(NULL,text,L"Rafi Check",MB_OK|style);}
static int copyReport(void){
 HGLOBAL mem=GlobalAlloc(GMEM_MOVEABLE,used+1);
 if(!mem)return 0;
 char *ptr=GlobalLock(mem);
 if(!ptr){GlobalFree(mem);return 0;}
 memcpy(ptr,report,used);ptr[used]=0;GlobalUnlock(mem);
 HWND owner=CreateWindowW(L"STATIC",L"",0,0,0,0,0,HWND_MESSAGE,NULL,NULL,NULL);
 int ok=0;
 if(owner&&OpenClipboard(owner)){
  ok=EmptyClipboard()&&SetClipboardData(CF_TEXT,mem);
  CloseClipboard();
 }
 if(owner)DestroyWindow(owner);
 if(!ok)GlobalFree(mem);
 return ok;
}
int WINAPI wWinMain(HINSTANCE a,HINSTANCE b,LPWSTR args,int show){
 (void)a;(void)b;(void)args;(void)show;
 int argc=0;LPWSTR *av=CommandLineToArgvW(GetCommandLineW(),&argc);
 if(av&&argc==3&&!wcscmp(av[1],L"--verify")&&wcslen(av[2])<N){
  wcscpy(base,av[2]);LocalFree(av);
  if(!scan())return 2;
  fwrite(report,1,used,stdout);return complete()?0:3;
 }
 if(av)LocalFree(av);
 if(!findgame()){
  int r=pick();if(!r)return 0;
  if(r<0){message(L"Could not find the game data there. Please choose ffxiv_dx11.exe inside a fully installed FFXIV game folder.",MB_ICONWARNING);return 1;}
 }
 if(!scan()){message(L"Rafi could not read the game index. Please wait for any game update to finish and try again.",MB_ICONWARNING);return 2;}
 wchar_t path[N],msg[N+256];
 int saved=save(path);
 const wchar_t *file=saved?wcsrchr(path,'\\')+1:L"";
 swprintf(msg,N+256,L"%ls\\n\\n%ls%ls\\n\\nCopy the report to paste into chat?\\nNothing is uploaded. No game files were changed.",
  complete()?L"Both minions checked!":L"Partial results. Please share them anyway.",
  saved?L"Saved on your Desktop as ":L"Desktop unavailable. Choose Yes to copy.",file);
 if(MessageBoxW(NULL,msg,L"Rafi Check 2.0",MB_YESNO|MB_ICONINFORMATION)==IDYES){
  if(copyReport()){message(L"Copied! Press Ctrl+V in chat to share the report.",MB_ICONINFORMATION);return 0;}
  message(saved?L"Could not copy. Please send the Desktop report instead.":L"Could not copy or save. Close other clipboard apps and retry.",MB_ICONWARNING);
 }
 return saved?0:3;
}
