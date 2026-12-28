"""Run in a disposable Python process against a local x64 OBS installation."""
import ctypes as c
import os
import pathlib
import sys
import time

root = pathlib.Path(__file__).resolve().parents[1]
runtime = pathlib.Path(sys.argv[1]).resolve()
os.chdir(runtime)
dlls = os.add_dll_directory(str(runtime))
obs = c.CDLL(str(runtime / "obs.dll"))
plugin = c.CDLL(str(root / "build/obs-plugin/Release/lensbridge-obs.dll"))
ptr = c.c_void_p
obs.obs_startup.restype = c.c_bool
obs.obs_source_create_private.restype = ptr
obs.obs_source_get_display_name.restype = c.c_char_p
plugin.obs_module_load.restype = c.c_bool
if plugin.obs_module_ver() != obs.obs_get_version():
    raise RuntimeError("OBS version mismatch")
if not obs.obs_startup(b"en-US", None, None):
    raise RuntimeError("libobs startup failed")
try:
    class Config(c.Structure):
        _fields_ = [("module",c.c_char_p)] + [(k,c.c_uint) for k in
            "fps den w h ow oh format adapter gpu space range scale".split()]
    config = Config(b"libobs-d3d11",30,1,640,360,640,360,7,0,0,0,0,0)
    assert obs.obs_reset_video(c.byref(config)) == 0
    assert plugin.obs_module_load()
    source_id = b"lensbridge_input_v1"
    assert obs.obs_source_get_display_name(source_id) == b"LensBridge Camera"
    audio_config = (c.c_uint32*2)(48000,2)
    assert obs.obs_reset_audio(audio_config)
    obs.obs_data_create.restype = ptr
    settings = ptr(obs.obs_data_create())
    obs.obs_data_set_bool(settings,b"audio",True)
    blocks = []
    @c.CFUNCTYPE(None,ptr,ptr,c.POINTER(ptr),c.c_bool)
    def capture(_, source, audio, muted):
        if audio[0]:
            blocks.append(abs(c.c_float.from_address(audio[0]).value))
    sources = []
    try:
        for name in (b"A", b"B"):
            source = ptr(obs.obs_source_create_private(source_id, name, settings))
            assert source.value
            sources.append(source)
            obs.obs_source_add_audio_capture_callback(source,capture,None)
            obs.obs_source_inc_showing(source)
        native = c.CDLL(str(root / "build/Release/Bridge.dll"))
        image = (c.c_uint32*(640*360))(*([0xffd32436]*(640*360)))
        sound = (c.c_float*1024)(*([0.25]*1024))
        colors = []
        @c.CFUNCTYPE(None, ptr, c.POINTER(ptr))
        def sample(_, data):
            if data[0]:
                colors.append(c.c_uint32.from_address(data[0]).value)
        obs.obs_add_raw_video_callback(None, sample, None)
        try:
            for src in sources:
                obs.obs_set_output_source(0, src)
                colors.clear()
                start = time.monotonic()
                for i in range(56):
                    assert native.publish(image,640,360,c.sizeof(image))
                    native.audio(sound,c.sizeof(sound))
                    time.sleep(max(0,start+(i+1)*1024/48000-time.monotonic()))
                print("raw frames",len(colors),"colors",set(map(hex,colors)))
                assert 0xffd32436 in colors
                print("audio blocks",len(blocks))
                assert blocks and max(blocks)>0.05
                blocks.clear()
        finally:
            obs.obs_set_output_source(0,None)
            obs.obs_remove_raw_video_callback(sample,None)
        for source in sources:
            obs.obs_source_dec_showing(source)
    finally:
        for source in sources:
            obs.obs_source_remove_audio_capture_callback(source,capture,None)
            obs.obs_source_release(source)
        obs.obs_data_release(settings)
    print("PASS module registration, two source instances and visibility lifecycle")
finally:
    obs.obs_shutdown()




