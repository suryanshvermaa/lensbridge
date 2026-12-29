// SPDX-License-Identifier: GPL-2.0-or-later
#include "audio.hpp"
#include <obs-module.h>
#include <util/platform.h>
#include <atomic>
#include <thread>
#include <memory>
#include <chrono>
OBS_DECLARE_MODULE()
#include "program.hpp"

namespace {
class Source {
    obs_source_t* source;
    lb::Channel frames;
    lb::Frame video;
    lb::Audio sound;
    std::atomic_bool showing{},audio{},vertical{};
    std::atomic_int delay{};
    std::jthread worker;
    void pump(std::stop_token stop){
        uint64_t last=0, nextAudio=0;
        while(!stop.stop_requested()){
            if(!showing){
                last=0;
                std::this_thread::sleep_for(std::chrono::milliseconds(100));
                continue;
            }
            if(frames.connect(lb::local,false) && frames.read(video)){
                auto m=video.meta;
                if(last!=m.sequence){
                    obs_source_frame frame{};
                    frame.data[0]=video.pixels.data();
                    frame.linesize[0]=m.stride;
                    frame.width=m.width;
                    frame.height=m.height;
                    frame.format=VIDEO_FORMAT_BGRA;
                    frame.full_range=true;
                    frame.flip=vertical.load();
                    frame.timestamp=os_gettime_ns();
                    obs_source_output_video(source,&frame);
                    last=m.sequence;
                }
            } else if(last && !video.meta.valid(GetTickCount64())){
                obs_source_output_video(source,nullptr);
                last=0;
            }
            lb::Block block;
            if(sound.transfer(block,false) && audio){
                obs_source_audio packet{};
                packet.samples_per_sec=48000;
                packet.speakers=SPEAKERS_MONO;
                packet.format=AUDIO_FORMAT_FLOAT;
                packet.frames=1024;
                packet.data[0]=reinterpret_cast<uint8_t*>(block.samples);
                auto now=os_gettime_ns();
                if(nextAudio+80000000<now || nextAudio>now+80000000) nextAudio=now;
                packet.timestamp=nextAudio+int64_t(delay.load())*1000000;
                nextAudio+=1024000000000ull/48000;
                obs_source_output_audio(source,&packet);
            }
            std::this_thread::sleep_for(std::chrono::milliseconds(5));
        }
    }
public:
    Source(obs_source_t* s,obs_data_t* settings):source(s){
        update(settings);
        worker=std::jthread([this](std::stop_token stop){
            try {pump(stop);} catch(...){obs_source_output_video(source,nullptr);}
        });
    }
    void visible(bool v){showing=v;}
    void update(obs_data_t* data){
        audio=obs_data_get_bool(data,"audio");
        vertical=obs_data_get_bool(data,"flip");
        delay=int(std::clamp<long long>(obs_data_get_int(data,"offset"),-500,500));
        obs_source_set_async_unbuffered(source,!obs_data_get_bool(data,"buffer"));
    }
};
}
bool obs_module_load(void){
    obs_source_info info{};
    info.id="lensbridge_input_v1";
    info.type=OBS_SOURCE_TYPE_INPUT;
    info.output_flags=OBS_SOURCE_ASYNC_VIDEO|OBS_SOURCE_AUDIO;
    info.get_name=[](void*){return "LensBridge Camera";};
    info.create=[](obs_data_t* d,obs_source_t* s)->void*{
        try{return new Source(s,d);}catch(...){return nullptr;}
    };
    info.destroy=[](void* p){delete static_cast<Source*>(p);};
    info.show=[](void* p){static_cast<Source*>(p)->visible(true);};
    info.hide=[](void* p){static_cast<Source*>(p)->visible(false);};
    info.update=[](void* p,obs_data_t* d){static_cast<Source*>(p)->update(d);};
    info.get_properties=[](void*){
        auto props=obs_properties_create();
        obs_properties_add_bool(props,"audio","Phone audio");
        obs_properties_add_int(props,"offset","Audio offset (ms)",-500,500,1);
        obs_properties_add_bool(props,"flip","Flip vertically");
        obs_properties_add_bool(props,"buffer","Enable OBS buffering");
        return props;
    };
    obs_register_source(&info);
    return true;
}
