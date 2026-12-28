#pragma once
#include "ring.hpp"
namespace lb {
struct Block {
    uint64_t seq,tick;
    float samples[1024];
};
struct AudioQueue {uint64_t head; Block blocks[16];};
class Audio {
    HANDLE mapping{},mutex{};
    AudioQueue* queue{};
    uint64_t cursor{};
public:
    Audio()=default;
    Audio(const Audio&)=delete;
    ~Audio(){
        if(queue) UnmapViewOfFile(queue);
        if(mapping) CloseHandle(mapping);
        if(mutex) CloseHandle(mutex);
    }
    bool transfer(Block& block,bool write){
        if(!mutex) mutex=CreateMutexW(nullptr,FALSE,L"Local\\LensBridge.Audio.Lock.1");
        if(!mutex) return false;
        auto result=WaitForSingleObject(mutex,0);
        if(result!=WAIT_OBJECT_0 && result!=WAIT_ABANDONED) return false;
        struct Unlock {HANDLE h;~Unlock(){ReleaseMutex(h);}} guard{mutex};
        if(!mapping) mapping=CreateFileMappingW(INVALID_HANDLE_VALUE,nullptr,PAGE_READWRITE,0,sizeof(AudioQueue),L"Local\\LensBridge.Audio.1");
        if(!mapping) return false;
        if(!queue) queue=(AudioQueue*)MapViewOfFile(mapping,FILE_MAP_WRITE,0,0,sizeof(AudioQueue));
        if(!queue) return false;
        auto head=queue->head;
        if(write){
            block.seq=head+1;
            block.tick=GetTickCount64();
            queue->blocks[block.seq%16]=block;
            queue->head=block.seq;
            return true;
        }
        if(head==cursor) return false;
        if(!cursor || head-cursor>8) cursor=head-1;
        ++cursor;
        block=queue->blocks[cursor%16];
        return block.seq==cursor && GetTickCount64()-block.tick<250;
    }
};
}
