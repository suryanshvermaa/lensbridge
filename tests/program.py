"""Run a private libobs instance. No synthetic input is published to the user's camera."""
import ctypes as c
import mmap
import os
from pathlib import Path
import struct
import sys
import time

root = Path(__file__).resolve().parents[1]
runtime = Path(sys.argv[1]).resolve()
os.chdir(runtime)
dlls = os.add_dll_directory(str(runtime))
obs = c.CDLL(str(runtime / "obs.dll"))
plugin = c.CDLL(str(root / "build/obs-plugin/Release/lensbridge-obs.dll"))

class Config(c.Structure):
    _fields_ = [("module", c.c_char_p)] + [(k,c.c_uint) for k in
        "fps den w h ow oh format adapter gpu space range scale".split()]

assert obs.obs_startup(b"en-US",None,None)
try:
    config=Config(b"libobs-d3d11",30,1,1280,720,1280,720,7,0,0,0,0,0)
    assert obs.obs_reset_video(c.byref(config))==0
    assert obs.obs_reset_audio((c.c_uint32*2)(48000,2))
    assert plugin.obs_module_load()
    plugin.obs_module_post_load()
    try:
        c.windll.kernel32.GetTickCount64.restype=c.c_uint64
        with mmap.mmap(-1,32+640*640*4,tagname=r"Local\LensBridge.Program.v1") as data:
            ticks=set()
            for _ in range(20):
                struct.pack_into("Q",data,0,c.windll.kernel32.GetTickCount64())
                time.sleep(.08)
                ticks.add(struct.unpack_from("Q",data,8)[0])
            assert len(ticks)>6, ticks
            assert struct.unpack_from("II",data,24)==(640,360)
            time.sleep(1.7)
            last=data[8:16]
            time.sleep(.4)
            assert data[8:16]==last
            print("PASS Program frames, aspect ratio and demand timeout")
    finally:
        plugin.obs_module_unload()
finally:
    obs.obs_shutdown()
