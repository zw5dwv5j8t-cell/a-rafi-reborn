#define wWinMain originalMain
#include "check.c"
#undef wWinMain
int wmain(void){
 wchar_t a[N],b[N];
 if(!findgame()||!scan()||!complete())return 1;
 if(!save(a)||!save(b)||!wcscmp(a,b))return 2;
 FILE *f=_wfopen(a,L"rb");char data[65536]={0};
 if(!f||fread(data,1,sizeof data,f)!=used||memcmp(data,report,used))return 3;
 fclose(f);
 puts("Automatic detection and two distinct Desktop reports passed");return 0;
}
