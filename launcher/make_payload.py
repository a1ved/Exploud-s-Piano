"""Prepare C payload and Windows .res from project source and unchanged ICO."""
from pathlib import Path
import struct, sys
root=Path(__file__).resolve().parent.parent
out=Path(sys.argv[1]);out.mkdir(parents=True,exist_ok=True)
files=sorted((root/'src').glob('*.cs'))+[root/'assets'/'Explouds-Piano.ico']
with (out/'embedded.h').open('w') as f:
    f.write('struct Source {const wchar_t *name; const unsigned char *data; unsigned size;};\n')
    for i,p in enumerate(files):
        b=p.read_bytes();f.write(f'static const unsigned char payload_{i}[]={{\n')
        for j in range(0,len(b),32): f.write(','.join(str(x) for x in b[j:j+32])+',\n')
        f.write('};\n')
    f.write('static const struct Source sources[]={\n')
    for i,p in enumerate(files):f.write(f'{{L"{p.name}",payload_{i},sizeof(payload_{i})}},\n')
    f.write('};\n')
ico=files[-1].read_bytes();_,typ,count=struct.unpack_from('<HHH',ico);assert typ==1
# Microsoft RES headers use ordinal type/name, DWORD-aligned data.
def res(t,n,b):
    return struct.pack('<IIHHHHIHHII',len(b),32,0xffff,t,0xffff,n,0,0x1030 if t else 0,0,0,0)+b+b'\0'*((-len(b))%4)
blob=res(0,0,b'');group=ico[:6]
for i in range(count):
    pos=6+16*i;w,h,c,r,planes,bits,size,offset=struct.unpack_from('<BBBBHHII',ico,pos)
    blob+=res(3,i+1,ico[offset:offset+size]);group+=struct.pack('<BBBBHHIH',w,h,c,r,planes,bits,size,i+1)
blob+=res(14,1,group);(out/'icon.res').write_bytes(blob)
