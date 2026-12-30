// Bounded readers for the inline parent, bone name and reference pose arrays.
// Unsupported encodings leave the comparison unknown.
#include <math.h>
enum { MAX_JOINTS=128, MAX_CLIPS=64 };
typedef struct {
 int count, parent[MAX_JOINTS];
 char name[MAX_JOINTS][64];
 float pose[MAX_JOINTS][12];
} Rig;
typedef struct {
 Rig rig;
 int skRev, papRev, clips, resident;
 byte_t rows[MAX_CLIPS][40];
 U model;
} Result;
static Result results[2];
static Result *current;
static int revision(const byte_t *p,U n){
 if(n<10||u32(p)!=0xcab00d1e||u32(p+4)!=0xd011face||p[8]!=2)return 0;
 return p[9]==6?3:p[9]==8?4:0;
}
static int number(const byte_t **pos,const byte_t *end){
 U v=0;
 for(int shift=0;shift<=14 && *pos<end;shift+=7){
  U b=*(*pos)++;
  v|=(b&127)<<shift;
  if(!(b&128))return (v&1)?-(int)(v>>1):(int)(v>>1);
 }
 return -999999;
}
static int parseRig(Rig *r,const byte_t *p,const byte_t *end){
 int n=number(&p,end);
 if(n<2||n>MAX_JOINTS||p==end||*p++!=8)return 0;
 for(int i=0;i<n;i++){
  int parent=number(&p,end);
  if(i==0?parent!=-1:parent<0||parent>=i)return 0;
  r->parent[i]=parent;
 }
 if(number(&p,end)!=n||p==end||*p++!=1)return 0;
 for(int i=0;i<n;i++){
  int len=number(&p,end);
  if(len<1||len>=64||end-p<len)return 0;
  for(int j=0;j<len;j++){
   int c=p[j];
   if(!((c>='a'&&c<='z')||(c>='A'&&c<='Z')||(c>='0'&&c<='9')||c=='_'))return 0;
  }
  memcpy(r->name[i],p,len);r->name[i][len]=0;p+=len;
 }
 if(number(&p,end)!=n||end-p<48*n)return 0;
 memcpy(r->pose,p,48*n);
 for(int i=0;i<n;i++){
  float *v=r->pose[i];
  for(int j=0;j<12;j++)if(!isfinite(v[j])||fabsf(v[j])>1000)return 0;
  float norm=0;
  for(int j=4;j<8;j++)norm+=v[j]*v[j];
  if(fabsf(norm-1)>0.01f)return 0;
 }
 r->count=n;return 1;
}
static void describeRig(const byte_t *p,U size){
 Rig *r=&current->rig;
 current->skRev=revision(p,size);
 logline(" | tag revision %d\r\n",current->skRev);
 for(U i=0;current->skRev && i+3<size;i++){
  if(p[i+1]!=8||p[i+2]!=3||!parseRig(r,p+i,p+size))continue;
  logline("%d joints | index parent name local Txyz Qxyzw Sxyz\r\n",r->count);
  for(int j=0;j<r->count;j++){
   float *v=r->pose[j];
   logline("%d %d %s",j,r->parent[j],r->name[j]);
   for(int k=0;k<11;k++)if(k!=3)logline(" %.8g",v[k]);
   logline("\r\n");
  }
  return;
 }
 logline("Joint hierarchy unavailable (unsupported layout or incomplete data).\r\n");
}
static const char *match(int known,int same){
 return !known?"unknown":same?"same":"different";
}
static int complete(void){
 for(int i=0;i<2;i++){
  Result *r=results+i;
  if(!r->rig.count||!r->clips||!r->papRev||!r->skRev)return 0;
 }
 return 1;
}
static void compare(void){
 Result *a=results,*b=results+1;
 int n=a->rig.count,m=b->rig.count,shared=0,same=n==m,pose=1;
 for(int i=0;i<n;i++){
  for(int j=0;j<m;j++)if(!strcmp(a->rig.name[i],b->rig.name[j])){shared++;break;}
  if(i>=m||strcmp(a->rig.name[i],b->rig.name[i])||a->rig.parent[i]!=b->rig.parent[i])same=0;
  if(i<m)for(int k=0;k<11;k++)if(k!=3&&fabsf(a->rig.pose[i][k]-b->rig.pose[i][k])>0.00001f)pose=0;
 }
 logline("\r\nCOMPARISON | Tiny Rat vs Royal Hound (0 = unavailable)\r\n");
 logline("Skeleton tag revisions %d / %d | animation tag revisions %d / %d\r\n",a->skRev,b->skRev,a->papRev,b->papRev);
 logline("Joints %d / %d | hierarchy and order: %s | local pose components: %s\r\n",n,m,match(n&&m,same),match(n&&m&&same,pose));
 if(n&&m)logline("Shared joint names: %d | rat only: %d | hound only: %d\r\n",shared,n-shared,m-shared);
 int slots=a->clips==b->clips;
 for(int i=0;i<a->clips;i++){
  if(i>=b->clips||strncmp((char*)a->rows[i],(char*)b->rows[i],32)||memcmp(a->rows[i]+32,b->rows[i]+32,8))slots=0;
 }
 logline("Resident monster.pap clips %d / %d | ordered names, types, tracks and faces: %s\r\n",a->clips,b->clips,match(a->clips&&b->clips,slots));
 logline("Metadata only. Runtime binding and playback are untested.\r\n");
}
