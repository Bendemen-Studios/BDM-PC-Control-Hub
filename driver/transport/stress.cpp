#include "pcm_ring.h"
#include <cassert>
#include <deque>
#include <random>
#include <vector>
int main(){std::mt19937 rng(12345); for(size_t frame: {4u,8u,24u,32u}) {std::vector<uint8_t> storage(frame*127); PcmRing r{}; assert(r.init(storage.data(),storage.size(),frame)); std::deque<uint8_t> model; for(int i=0;i<100000;i++){size_t n=(rng()%256)*frame;std::vector<uint8_t> b(n); if(!n)continue; if(rng()%2){for(auto &v:b)v=uint8_t(rng());assert(r.push(b.data(),n)==n);for(auto v:b)model.push_back(v);while(model.size()>storage.size())model.pop_front();}else{size_t expected=std::min(n,model.size());assert(r.pull(b.data(),n)==expected);for(size_t j=0;j<n;j++){if(j<expected){assert(b[j]==model.front());model.pop_front();}else assert(b[j]==0);}}assert(r.used==model.size());}}}
