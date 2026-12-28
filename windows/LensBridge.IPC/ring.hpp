#pragma once
#include <windows.h>
#include <sddl.h>
#include <cstdint>
#include <string>
#include <vector>
#include <algorithm>

namespace lb {
constexpr unsigned capacity=3840*2160*4, version=1, bgra=0x41524742;
struct Header {
    unsigned abi,format,width,height,stride,bytes;
    uint64_t sequence,tick;
    bool valid(uint64_t now) const {
        return abi==version && format==bgra && sequence && width && height &&
            width<=3840 && height<=3840 && stride==width*4 &&
            bytes==stride*height && bytes<=capacity && now-tick<1000;
    }
};
struct Slot { Header meta; unsigned char pixels[capacity]; };
struct Ring { Slot slots[3]; };
static_assert(sizeof(Header)==40);
struct Frame { Header meta{}; std::vector<unsigned char> pixels; };

// One nonblocking kernel mutex per slot. An abandoned write is marked invalid
// before touching any pixel, and the commit sequence is stored last.
class Channel {
    HANDLE mapping{}, locks[3]{};
    Ring* ring{};
    uint64_t seq{};
    bool acquire(int i) {
        auto result=WaitForSingleObject(locks[i],0);
        return result==WAIT_OBJECT_0 || result==WAIT_ABANDONED;
    }
    struct Release { HANDLE h; ~Release(){ReleaseMutex(h);} };
public:
    Channel()=default;
    Channel(const Channel&)=delete;
    ~Channel(){
        if(ring) UnmapViewOfFile(ring);
        if(mapping) CloseHandle(mapping);
        for(auto h:locks) if(h) CloseHandle(h);
    }
    bool connect(const std::wstring& name,bool create, SECURITY_ATTRIBUTES* sa=nullptr) {
        if(ring) return true;
        if(!mapping) mapping=create ?
            CreateFileMappingW(INVALID_HANDLE_VALUE,sa,PAGE_READWRITE,0,sizeof(Ring),name.c_str()):
            OpenFileMappingW(FILE_MAP_WRITE,FALSE,name.c_str());
        if(!mapping) return false;
        for(int i=0;i<3;i++){
            auto key=name+std::to_wstring(i);
            if(!locks[i]) locks[i]=create?CreateMutexW(sa,FALSE,key.c_str()):
                OpenMutexW(SYNCHRONIZE|MUTEX_MODIFY_STATE,FALSE,key.c_str());
            if(!locks[i]) return false;
        }
        ring=static_cast<Ring*>(MapViewOfFile(mapping,FILE_MAP_WRITE,0,0,sizeof(Ring)));
        return ring!=nullptr;
    }
    bool write(const void* pixels,unsigned w,unsigned h,unsigned size) {
        auto now=GetTickCount64();
        Header info{version,bgra,w,h,w*4,size,std::max(seq+1,now*1024),now};
        if(!ring || !pixels || !info.valid(now)) return false;
        seq=info.sequence;
        for(int n=0;n<3;n++){
            int i=(seq+n)%3;
            if(!acquire(i)) continue;
            Release guard{locks[i]};
            auto& slot=ring->slots[i];
            slot.meta.sequence=0;
            MemoryBarrier();
            memcpy(slot.pixels,pixels,size);
            slot.meta=info;
            return true;
        }
        return false;
    }
    bool read(Frame& f) {
        if(!ring) return false;
        int best=-1;
        uint64_t newest=0;
        for(int i=0;i<3;i++){
            if(!acquire(i)) continue;
            Release guard{locks[i]};
            auto m=ring->slots[i].meta;
            if(m.valid(GetTickCount64()) && m.sequence>newest) {
                best=i; newest=m.sequence;
            }
        }
        if(best<0 || !acquire(best)) return false;
        Release guard{locks[best]};
        auto& slot=ring->slots[best];
        if(!slot.meta.valid(GetTickCount64())) return false;
        if(f.meta.sequence!=slot.meta.sequence) {
            f.pixels.assign(slot.pixels,slot.pixels+slot.meta.bytes);
            f.meta=slot.meta;
        }
        return true;
    }
};
constexpr auto local=L"Local\\LensBridge.v1";
constexpr auto camera=L"Global\\LensBridge.Camera.v1";
class Publisher {
    Channel desktop,service;
public:
    bool send(const void* p,unsigned w,unsigned h,unsigned size) {
        if(service.connect(camera,false)) service.write(p,w,h,size);
        return desktop.connect(local,true) && desktop.write(p,w,h,size);
    }
};
}
