"""Read-only Windows process identity and Application Error evidence for Nachtua."""
import ctypes as ct
from ctypes import wintypes as wt
from pathlib import Path
import os, subprocess
import xml.etree.ElementTree as ET

CLIENT=Path(os.environ["LOCALAPPDATA"])/"Nachtua/current/Nachtua.exe"
if not CLIENT.is_file():CLIENT=Path(os.environ["LOCALAPPDATA"])/"VibeSkua/current/Nachtua.exe"
kernel=ct.WinDLL("kernel32",use_last_error=True)
kernel.OpenProcess.restype=wt.HANDLE
kernel.CreateToolhelp32Snapshot.restype=wt.HANDLE

class Entry(ct.Structure):
    _fields_=[("size",wt.DWORD),("usage",wt.DWORD),("pid",wt.DWORD),
              ("heap",ct.c_size_t),("module",wt.DWORD),("threads",wt.DWORD),
              ("parent",wt.DWORD),("priority",wt.LONG),("flags",wt.DWORD),
              ("exe",wt.WCHAR*260)]

def parents():
    snapshot=kernel.CreateToolhelp32Snapshot(2,0)  # TH32CS_SNAPPROCESS
    if snapshot==wt.HANDLE(-1).value:raise ct.WinError(ct.get_last_error())
    handle=wt.HANDLE(snapshot)
    try:
        result={}
        e=Entry()
        e.size=ct.sizeof(e)
        more=kernel.Process32FirstW(handle,ct.byref(e))
        while more:
            if e.exe.lower()==CLIENT.name.lower():result[e.pid]=e.parent
            more=kernel.Process32NextW(handle,ct.byref(e))
        return result
    finally:kernel.CloseHandle(handle)

class Process:
    """Keep a query-only handle so exit times remain available after PID reuse."""
    def __init__(self,pid,expected=CLIENT):
        self.handle=wt.HANDLE(kernel.OpenProcess(0x1000,False,pid))
        if not self.handle:raise ct.WinError(ct.get_last_error())
        try:
            buf=ct.create_unicode_buffer(32768)
            size=wt.DWORD(len(buf))
            if not kernel.QueryFullProcessImageNameW(self.handle,0,buf,ct.byref(size)):
                raise ct.WinError(ct.get_last_error())
            if Path(buf.value)!=expected:raise ValueError("Unexpected process image")
            birth,end=self.times()
            if end or not birth:raise ValueError("Already exited")
            self.key=(pid,birth)
        except Exception:
            self.close()
            raise

    def times(self):
        values=[ct.c_ulonglong() for _ in range(4)]
        if not kernel.GetProcessTimes(self.handle,*(ct.byref(x) for x in values)):
            raise ct.WinError(ct.get_last_error())
        return values[0].value,values[1].value

    def close(self):
        if self.handle:
            kernel.CloseHandle(self.handle)
            self.handle=None

def crash_key(data):
    try:
        if data["AppName"].casefold()!="nachtua.exe" or Path(data["AppPath"])!=CLIENT:return None
        pid=int(data["ProcessId"],0)
        birth=int(data["ProcessCreationTime"],0)
        if pid>0 and birth>0:return pid,birth
    except (ValueError,KeyError,TypeError,AttributeError):
        return None

def crash_events():
    # 1000 identifies a faulting executable. 1002 (hang) and generic exits do not.
    query="*[System[Provider[@Name='Application Error'] and EventID=1000] and EventData[Data[@Name='AppName']='Nachtua.exe']]"
    xml=subprocess.check_output([str(Path(os.environ["SystemRoot"])/"System32/wevtutil.exe"),
        "qe","Application","/q:"+query,"/uni:true","/f:xml","/e:Events","/rd:true","/c:64"],
        creationflags=subprocess.CREATE_NO_WINDOW,timeout=8,stderr=subprocess.DEVNULL)
    events=set()
    for event in ET.fromstring(xml.decode("utf-16")):
        key=crash_key({x.get("Name"):x.text for x in event.findall("./{*}EventData/{*}Data")})
        if key:events.add(key)
    return events

def crash_reason(child,host,exits,events):
    end=exits.get(child,0)
    if not end:return None
    if child in events:return "client"
    parent_end=exits.get(host,0)
    if host and host in events and parent_end and 0<=end-parent_end<=5*10_000_000:
        return "host"
    return None

