"""Minimal reader and writer of Ogre .mesh files, the format of Kenshi's models."""
import struct
def read(path):
    d=open(path,'rb').read(); p=[2]
    def u(f):
        v=struct.unpack_from('<'+f,d,p[0]); p[0]+=struct.calcsize('<'+f); return v[0] if len(v)==1 else v
    def s():
        e=d.index(b'\n',p[0]); r=d[p[0]:e].decode('latin1'); p[0]=e+1; return r
    out={'version':s(),'subs':[],'chunks':[]}
    def chunks(end):
        while p[0]+6<=end:
            q=p[0]; i,l=u('HI'); yield i,q+l; 
    def geom(end):
        g={'n':u('I'),'el':[],'buf':{}}
        while p[0]+6<=len(d):
            q=p[0]; i,l=struct.unpack_from('<HI',d,q)
            if i==0x5100: p[0]+=6
            elif i==0x5110: p[0]+=6; g['el'].append(u('5H'))
            elif i==0x5200: p[0]+=6; b,sz=u('HH')
            elif i==0x5210: p[0]+=6; g['buf'][b]=(sz,d[p[0]:p[0]+sz*g['n']]); p[0]+=sz*g['n']
            else: break
        return g
    while p[0]+6<=len(d):
        q=p[0]; i,l=u('HI'); out['chunks'].append((hex(i),l))
        if i==0x3000: out['skel']=u('B')
        elif i==0x4000:
            m={'mat':s(),'shared':u('B'),'bones':[]}; n=u('I'); w=u('B')
            m['idx']=list(struct.unpack_from('<%d%s'%(n,'I' if w else 'H'),d,p[0])); p[0]+=n*(4 if w else 2); out['subs'].append(m)
        elif i==0x5000: out['subs'][-1]['geom']=geom(q+l)
        elif i==0x4100: out['subs'][-1]['bones'].append(u('IHf'))
        elif i==0x6000: out['skeleton']=s()
        elif i==0x9000: out['bounds']=u('7f')
        else: p[0]=q+l
    out['chunks']=[c for k,c in enumerate(out['chunks']) if k==0 or c[0]!=out['chunks'][k-1][0]]
    return out
def attr(g,sem,idx=0):
    for src,t,se,off,i in g['el']:
        if se==sem and i==idx:
            sz,b=g['buf'][src]; k={0:1,1:2,2:3,3:4}.get(t)
            return [struct.unpack_from('<%df'%k if k else '<4B',b,off+sz*v) for v in range(g['n'])]
def write(path, verts, tris, skeleton, bones, material):
    """verts: list of (pos3, normal3, uv2, binormal3, tangent3); bones: list of (vertex, bone, weight)."""
    c=lambda i,b: struct.pack('<HI',i,len(b)+6)+b
    n=len(verts); wide=n>65535
    el=[(0,2,1,0,0),(0,2,4,12,0),(1,1,7,0,0),(1,2,8,8,0),(1,2,9,20,0)]
    b0=b''.join(struct.pack('<6f',*v[0],*v[1]) for v in verts)
    b1=b''.join(struct.pack('<8f',*v[2],*v[3],*v[4]) for v in verts)
    geom=c(0x5000,struct.pack('<I',n)+c(0x5100,b''.join(c(0x5110,struct.pack('<5H',*e)) for e in el))
        +c(0x5200,struct.pack('<HH',0,24)+c(0x5210,b0))+c(0x5200,struct.pack('<HH',1,32)+c(0x5210,b1)))
    idx=[i for t in tris for i in t]
    sub=c(0x4000,material.encode()+b'\n'+struct.pack('<BIB',0,len(idx),wide)+struct.pack('<%d%s'%(len(idx),'I' if wide else 'H'),*idx)
        +geom+c(0x4010,struct.pack('<H',4))+b''.join(c(0x4100,struct.pack('<IHf',*x)) for x in bones))
    P=[v[0] for v in verts]; lo=[min(a) for a in zip(*P)]; hi=[max(a) for a in zip(*P)]
    r=max(sum(x*x for x in p)**.5 for p in P)
    body=struct.pack('<B',1)+sub+c(0x6000,skeleton.encode()+b'\n')+c(0x9000,struct.pack('<7f',*lo,*hi,r))
    open(path,'wb').write(struct.pack('<H',0x1000)+b'[MeshSerializer_v1.8]\n'+c(0x3000,body))
