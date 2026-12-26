#include "pcm_ring.h"
#include <cassert>
int main(){uint8_t storage[6][16]={}, in[24], out[24]; PcmRing r[6]={}; for(int i=0;i<24;i++)in[i]=i+1;for(int i=0;i<6;i++)assert(r[i].init(storage[i],16,4));assert(r[0].push(in,12)==12);assert(r[1].pull(out,8)==0&&out[0]==0);assert(r[0].pull(out,8)==8&&out[7]==8);assert(r[0].push(in+12,12)==12);assert(r[0].pull(out,20)==16&&out[0]==9&&out[15]==24&&out[16]==0);assert(r[0].push(in,24)==24);assert(r[0].pull(out,16)==16&&out[0]==9&&out[15]==24);assert(r[0].push(in,3)==0);assert(r[0].pull(out,4)==0&&out[3]==0);}
