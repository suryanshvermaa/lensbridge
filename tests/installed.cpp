#include "ring.hpp"
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <wrl.h>
#include <thread>
#include <cstdio>
using Microsoft::WRL::ComPtr;
#define CHECK(x) do{ HRESULT rc=(x);if(FAILED(rc)){printf("%s failed %08lx\n",#x,rc);return 1;}}while(0)
int test(bool chart,bool live){
    const bool synthetic=!chart && !live;
    if(synthetic)for(auto key:{lb::local,lb::camera}){
        lb::Channel channel;
        lb::Frame f;
        if(channel.connect(key,false) && channel.read(f)){
            puts("Active stream. Stop LensBridge streaming before this test.");
            return 3;
        }
    }
    ComPtr<IMFAttributes> attr;
    CHECK(MFCreateAttributes(&attr,1));
    CHECK(attr->SetGUID(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE,MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID));
    IMFActivate** devices=nullptr;
    UINT32 count=0;
    CHECK(MFEnumDeviceSources(attr.Get(),&devices,&count));
    ComPtr<IMFActivate> activation;
    for(unsigned i=0;i<count;i++){
        wchar_t name[512]{};
        if(SUCCEEDED(devices[i]->GetString(MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME,name,512,nullptr)) &&
           !wcscmp(name,L"LensBridge Camera (Windows Virtual Camera)")) activation=devices[i];
        devices[i]->Release();
    }
    CoTaskMemFree(devices);
    if(!activation){puts("LensBridge Camera not installed");return 2;}
    ComPtr<IMFMediaSource> source;
    CHECK(activation->ActivateObject(IID_PPV_ARGS(&source)));
    ComPtr<IMFSourceReader> reader;
    CHECK(MFCreateSourceReaderFromMediaSource(source.Get(),nullptr,&reader));
    constexpr DWORD video=MF_SOURCE_READER_FIRST_VIDEO_STREAM;
    ComPtr<IMFMediaType> type;
    CHECK(MFCreateMediaType(&type));
    CHECK(type->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Video));
    CHECK(type->SetGUID(MF_MT_SUBTYPE,MFVideoFormat_NV12));
    CHECK(reader->SetCurrentMediaType(video,nullptr,type.Get()));
    CHECK(reader->GetCurrentMediaType(video,&type));
    UINT32 w,h;
    CHECK(MFGetAttributeSize(type.Get(),MF_MT_FRAME_SIZE,&w,&h));
    printf("NV12 %ux%u\n",w,h);
    if(w!=1280||h!=720)return 4;
    std::jthread publish;
    if(synthetic)publish=std::jthread([](std::stop_token stop){
        lb::Publisher stream;
        std::vector<unsigned> pixels(640*360);
        for(int i=0;i<300 && !stop.stop_requested();i++){
            std::fill_n(pixels.begin(),pixels.size(),(i/8)%2?0xffffffffu:0xff000000u);
            stream.send(pixels.data(),640,360,640*360*4);
            Sleep(33);
        }
    });
    int chartFrames=0;
    int changes=0;
    std::vector<BYTE> previous;
    int black=0,white=0,samples=0;
    LONGLONG last=-1;
    for(int n=0;n<70;n++){
        DWORD flags=0;
        LONGLONG time=0;
        ComPtr<IMFSample> sample;
        CHECK(reader->ReadSample(video,0,nullptr,&flags,&time,&sample));
        if(!sample)continue;
        if(samples && time<=last)return 5;
        last=time;
        ComPtr<IMFMediaBuffer> buffer;
        CHECK(sample->ConvertToContiguousBuffer(&buffer));
        BYTE* data;DWORD length;
        CHECK(buffer->Lock(&data,nullptr,&length));
        if(live && length>=w*h){
            if(!previous.empty() && memcmp(previous.data(),data,w*h)!=0)++changes;
            previous.assign(data,data+w*h);
        }
        if(length>=w*h){black+=data[0]>=13 && data[0]<=19;white+=data[0]>=230;}
        if(chart && length>=w*h){
            // A portrait QR board is white on both ends, with a dark
            // quiet surround outside the pillarboxed content.
            int dark=0,light=0;
            for(unsigned y=h/3;y<h*2/3;y+=3)
                for(unsigned x=w/2-90;x<w/2+90;x+=3){
                    dark+=data[y*w+x]<65;
                    light+=data[y*w+x]>190;
                }
            chartFrames+=data[0]<65 && data[30*w+w/2]>190 && dark>200 && light>200;
        }
        CHECK(buffer->Unlock());
        ++samples;
    }
    publish.request_stop();
    reader.Reset();
    CHECK(activation->ShutdownObject());
    if(live){
        printf("Live samples=%d changed frames=%d\n",samples,changes);
        return samples>=50 && changes>0?0:9;
    }
    if(chart){
        printf("frames=%d portrait QR matches=%d\n",samples,chartFrames);
        return chartFrames>=20?0:7;
    }
    printf("frames=%d black=%d white=%d\n",samples,black,white);
    return (samples>=50 && black>=10 && white>=10)?0:6;
}
int main(int argc,char** argv){
    const bool chart=argc==2 && !strcmp(argv[1],"--portrait-chart");
    const bool live=argc==2 && !strcmp(argv[1],"--live");
    if(argc>1 && !chart && !live)return 8;
    CHECK(CoInitializeEx(nullptr,COINIT_MULTITHREADED));
    CHECK(MFStartup(MF_VERSION));
    int rc=test(chart,live);
    MFShutdown();
    CoUninitialize();
    return rc;
}

