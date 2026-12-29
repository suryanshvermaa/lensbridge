#pragma once
#include <cmath>
#include <mutex>
// Shared only within this Windows logon. Consumers refresh demand while visible.
// 0 demand, 8 publication tick, 16 stereo peaks, 24 content size, 32 BGRA.
class ProgramTap {
    HANDLE map{},guard{};
    unsigned char* view{};
    std::atomic<float> peaks[2]{};
    unsigned w{},h{};
    bool active=false;
    std::jthread worker;
    static void meter(void* opaque,size_t,audio_data* data){
        auto& self=*static_cast<ProgramTap*>(opaque);
        for(int i=0;i<2;i++){
            auto samples=reinterpret_cast<float*>(data->data[i]);
            if(!samples)continue;
            float peak=0;
            for(unsigned j=0;j<data->frames;j++)peak=std::max(peak,std::abs(samples[j]));
            self.peaks[i]=std::max(peak,self.peaks[i].load()*0.85f);
        }
    }
    static void frame(void* opaque,video_data* data){
        auto& self=*static_cast<ProgramTap*>(opaque);
        if(!data->data[0] || data->linesize[0]<self.w*4)return;
        DWORD held=WaitForSingleObject(self.guard,0);
        if(held!=WAIT_OBJECT_0 && held!=WAIT_ABANDONED)return;
        auto out=self.view;
        for(unsigned y=0;y<self.h;y++)
            memcpy(out+32+y*self.w*4,data->data[0]+y*data->linesize[0],self.w*4);
        for(int i=0;i<2;i++)reinterpret_cast<float*>(out+16)[i]=self.peaks[i];
        reinterpret_cast<unsigned*>(out+24)[0]=self.w;
        reinterpret_cast<unsigned*>(out+24)[1]=self.h;
        *reinterpret_cast<ULONGLONG*>(out+8)=GetTickCount64();
        ReleaseMutex(self.guard);
    }
    void detach(){
        if(!active)return;
        obs_remove_raw_video_callback(frame,this);
        obs_remove_raw_audio_callback(0,meter,this);
        active=false;
    }
    void run(std::stop_token stop){
        while(!stop.stop_requested()){
            auto tick=InterlockedCompareExchange64(reinterpret_cast<volatile LONG64*>(view),0,0);
            if(!tick || GetTickCount64()-tick>1200)detach();
            else if(!active){
                obs_video_info v{};
                if(obs_get_video_info(&v) && v.output_width && v.output_height && v.fps_den){
                    double scale=std::min(640.0/v.output_width,640.0/v.output_height);
                    w=std::clamp(unsigned(v.output_width*scale)&~1u,2u,640u);
                    h=std::clamp(unsigned(v.output_height*scale)&~1u,2u,640u);
                    video_scale_info video{VIDEO_FORMAT_BGRA,w,h,VIDEO_RANGE_FULL,VIDEO_CS_709};
                    audio_convert_info audio{48000,AUDIO_FORMAT_FLOAT_PLANAR,SPEAKERS_STEREO};
                    obs_add_raw_video_callback2(&video,std::max(1u,v.fps_num/v.fps_den/15),frame,this);
                    obs_add_raw_audio_callback(0,&audio,meter,this);
                    active=true;
                }
            }
            Sleep(150);
        }
        detach();
    }
public:
    ProgramTap(){
        guard=CreateMutexW(nullptr,FALSE,L"Local\\LensBridge.Program.Lock.v1");
        map=CreateFileMappingW(INVALID_HANDLE_VALUE,nullptr,PAGE_READWRITE,0,32+640*640*4,L"Local\\LensBridge.Program.v1");
        if(map && guard)view=static_cast<unsigned char*>(MapViewOfFile(map,FILE_MAP_WRITE,0,0,32+640*640*4));
        if(view)worker=std::jthread([this](std::stop_token stop){run(stop);});
    }
    ~ProgramTap(){
        if(worker.joinable()){worker.request_stop();worker.join();}
        if(view)UnmapViewOfFile(view);
        if(map)CloseHandle(map);
        if(guard)CloseHandle(guard);
    }
};
static ProgramTap* programTap;
void obs_module_post_load(void){try{programTap=new ProgramTap();}catch(...){}}
void obs_module_unload(void){delete programTap;programTap=nullptr;}
