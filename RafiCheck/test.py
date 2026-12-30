"""Run under Wine from this directory. No installed game required."""
import struct, subprocess, tempfile, zlib
from pathlib import Path

def pack(fmt,*args): return struct.pack('<'+fmt,*args)
def key(s): return zlib.crc32(s.encode())^0xffffffff
def rig(child):
    pose=pack('12f',0,0,0,0,0,0,0,1,1,1,1,0)
    return magic+b'\x04\x08\x03\0\x04\x01\x0cn_root'+bytes([2*len(child)])+child+b'\x04'+pose*2

magic=bytes.fromhex('1e0db0cacefa11d00206')
def fixture(root, dog=True, different=False, local=None):
    folder=root/'sqpack/ffxiv'
    folder.mkdir(exist_ok=True,parents=True)
    data=bytearray(2048)
    rows=[]
    def add(path,src,compress):
        d,name=path.rsplit('/',1)
        rows.append(pack('4I',key(name),key(d),len(data)//8,0))
        chunks=[src[i:i+16000] for i in range(0,len(src),16000)]
        h=pack('6I',128,2,len(src),0,0,len(chunks))
        blocks=b''
        for chunk in chunks:
            payload=zlib.compress(chunk)[2:-4] if compress else chunk
            block=pack('4I',16,0,len(payload) if compress else 32000,len(chunk))+payload
            block+=bytes(-len(block)%128)
            h+=pack('IHH',len(blocks),len(block),len(chunk))
            blocks+=block
        data.extend(h.ljust(128,b'\0')+blocks)
    for m in ([8007,8504] if dog else [8007]):
        changed=m==8504 and different
        prefix=f'chara/monster/m{m}/'
        sk=pack('4I',0x736b6c62,0x31333030,0,112).ljust(112,b'\0')
        sk+=local if local is not None else rig(b'j_paw' if changed else b'j_head')
        add(prefix+f'skeleton/base/b0001/skl_m{m}b0001.sklb',sk,False)
        pap=pack('4sIHHBBIII',b'pap ',0x20001,3,m,1,0,26,146,14224)
        for i,name in enumerate([b'cbnm_02f_lp0',b'cbnm_id0',b'cbnm_idact1']):
            pap+=pack('32sHhI',name,0,2-i if changed else i,0)
        add(prefix+'animation/a0001/bt_common/resident/monster.pap',pap+magic+b'PRIVATE_MARKER'*1200,True)
    idx=folder/'040000.win32.index'
    dat=folder/'040000.win32.dat0'
    idx.write_bytes(pack('8sII',b'SqPack',0,1024).ljust(1024,b'\0')+pack('4I',1024,1,2048,16*len(rows)).ljust(1024,b'\0')+b''.join(rows))
    dat.write_bytes(data)
    return idx,dat

def run(root,expected):
    p=subprocess.run(['wine','RafiCheck-v2.exe','--verify','Z:'+str(root.absolute()).replace('/','\\')],capture_output=True,timeout=60)
    assert p.returncode==expected,(p.returncode,p.stdout[-600:],p.stderr[-500:])
    assert b'PRIVATE' not in p.stdout and b'fixture' not in p.stdout
    return p.stdout

if __name__=='__main__':
    with tempfile.TemporaryDirectory(prefix='fixture Ü') as path:
        root=Path(path)
        fixture(root)
        out=run(root,0)
        assert b'faces: same' in out and b'order: same' in out and b'Shared joint names: 2' in out
        fixture(root,different=True)
        out=run(root,0)
        assert b'faces: different' in out and b'order: different' in out and b'Shared joint names: 1' in out
        fixture(root,dog=False)
        assert b'faces: unknown' in run(root,3)
        idx,dat=fixture(root,local=rig(b'j_head')[:-2])
        assert b'order: unknown' in run(root,3)
        dat.write_bytes(dat.read_bytes()[:2100])
        assert b'unreadable 2' in run(root,3)
        idx.write_bytes(b'bad')
        run(root,2)
        print('Six comparison, partial data and corruption scenarios passed.')
