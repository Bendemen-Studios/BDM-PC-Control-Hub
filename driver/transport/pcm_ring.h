#pragma once
#include <stddef.h>
#include <stdint.h>
// Caller owns storage and serializes access (kernel integration must use appropriate locking).
struct PcmRing {
 uint8_t* data; size_t capacity, frame, read, used;
 bool init(uint8_t* p,size_t bytes,size_t frameBytes) {
  if(!p || !frameBytes || bytes<frameBytes || bytes%frameBytes) return false;
  data=p;capacity=bytes;frame=frameBytes;read=used=0;return true;
 }
 size_t push(const uint8_t* p,size_t bytes) {
  if(!p || !frame || bytes%frame) return 0;
  size_t accepted=bytes; if(bytes>capacity){p+=bytes-capacity;bytes=capacity;}
  if(bytes>capacity-used){size_t drop=bytes-(capacity-used);read=(read+drop)%capacity;used-=drop;}
  size_t pos=(read+used)%capacity;
  for(size_t i=0;i<bytes;++i){data[pos]=p[i];pos=(pos+1)%capacity;}
  used+=bytes;return accepted;
 }
 size_t pull(uint8_t* p,size_t bytes) {
  if(!p || !frame || bytes%frame)return 0;
  size_t actual=bytes<used?bytes:used;
  for(size_t i=0;i<actual;++i){p[i]=data[read];read=(read+1)%capacity;}
  for(size_t i=actual;i<bytes;++i)p[i]=0;
  used-=actual;return actual;
 }
};
