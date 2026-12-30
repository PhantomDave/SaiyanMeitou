"""Builds the hair meshes in mod/hair from styles.py, fitted to Saiyan Race's heads. Only needed after a change to styles.py.

    pip install bpy        (Blender as a Python module: it wants the Python version named on its PyPI page)
    python hair/build.py "<Workshop folder>/1661539354/character/meshes/saiyan"

The heads are only measured: nothing of Saiyan Race ends up in the meshes."""
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ogre, bpy, bmesh
from mathutils import Vector as V, bvhtree
from styles import HAIRLINES, STYLES

HEAD, SPINE = 21, 14  # bones, the same numbers in both skeletons
toB = lambda p: V((p[0], -p[2], p[1]))  # Kenshi has y up, Blender z
toG = lambda p: (p[0], p[2], -p[1])

def direction(az, el):
    a, e = math.radians(az), math.radians(el)
    return V((math.sin(a)*math.cos(e), -math.cos(a)*math.cos(e), math.sin(e)))

class Head:
    def __init__(self, path):
        sub = ogre.read(path)['subs'][0]
        self.points = [toB(p) for p in ogre.attr(sub['geom'], 1)]
        self.faces = [tuple(sub['idx'][i:i+3]) for i in range(0, len(sub['idx']), 3)]
        self.uvs = ogre.attr(sub['geom'], 7)
        on = {v for v, b, w in sub['bones'] if b == HEAD and w > .5}
        self.tree = bvhtree.BVHTree.FromPolygons(self.points, [f for f in self.faces if on.issuperset(f)])
        top = max(self.points[i].z for i in on)
        crown = [self.points[i].x for i in on if self.points[i].z > top-.8]
        self.centre = V((sum(crown)/len(crown), 0, top-1.26))

    def scalp(self, az, el):
        d = direction(az, el); hit = self.tree.ray_cast(self.centre+d*4, -d)[0]
        # the ears stick out: stay on the skull under them
        return self.centre + d*min((hit-self.centre).length if hit else 1, .92/max(abs(d.x), .01)), d

class Hair:
    def __init__(self, head, style):
        self.head, self.verts, self.uvs, self.faces = head, [], [], []
        self.random = random.Random(7)
        self.cap(HAIRLINES[style['line']])
        for l in style['locks']: self.lock(**l)

    def add(self, rings, uvs):
        base, n = len(self.verts), len(rings[0])
        for r, u in zip(rings, uvs): self.verts += r; self.uvs += u
        self.faces += [(a, a+1, a+n+1, a+n) for i in range(len(rings)-1) for a in range(base+i*n, base+i*n+n-1)]

    def lock(self, az, el, tip, width, ctrl, lift, flat, fore):
        root, normal = self.head.scalp(az, el); root = root - normal*.12
        tip = self.head.centre + V(tip); length = (tip-root).length
        ctrl = self.head.centre + V(ctrl) if ctrl else root + (normal*.6+(tip-root).normalized()*.4).normalized()*length*lift
        n, k = (12 if length > 4 else 8), 8
        u0, side, rings, uvs = self.random.uniform(.08, .62), None, [], []
        for i in range(n+1):
            t = i/n
            p = root*(1-t)**2 + ctrl*2*t*(1-t) + tip*t*t
            d = ((ctrl-root)*(1-t) + (tip-ctrl)*t).normalized()
            if side is None:
                side = d.cross(normal)
                if side.length < .15: side = d.cross(V((1, 0, 0)))
            side = (side-d*side.dot(d)).normalized()  # carried along the lock, so it never twists
            up = side.cross(d)
            r = width*(1+.35*math.sin(math.pi*min(t*1.6, 1)))*(1-t**1.7) + .002
            rings.append([p + side*math.cos(a)*r + up*math.sin(a)*r*flat*(1.16 if abs(math.sin(a)) > .9 else 1) for a in (2*math.pi*j/k for j in range(k+1))])
            uvs.append([(u0+.3*j/k, .16+.46*t) for j in range(k+1)])  # the part of the texture with no holes
        self.add(rings, uvs)

    def cap(self, line):
        """Covers the scalp under the locks, with a jagged edge."""
        def edge(az):
            a = abs((az+180) % 360-180)
            for (a0, e0), (a1, e1) in zip(line, line[1:]):
                if a <= a1: return e0+(e1-e0)*(a-a0)/(a1-a0)
        around, rows, rings, uvs = 48, 8, [], []
        for i in range(rows+1):
            ring, uv = [], []
            for j in range(around+1):
                az = 360*j/around; e0 = edge(az)-(4 if j % 2 and i == 0 else 0)
                p, d = self.head.scalp(az, e0+(90-e0)*i/rows)
                ring.append(p+d*(.01+.06*min(i/2, 1))); uv.append((.08+.84*abs(2*(j/around*4 % 1)-1), .60-.42*i/rows))
            rings.append(ring); uvs.append(uv)
        self.add(rings, uvs)

    def mesh(self, name):
        me = bpy.data.meshes.new(name); me.from_pydata(self.verts, [], self.faces)
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(me); bm.free()
        layer = me.uv_layers.new(name='uv')
        for l in me.loops: u, v = self.uvs[l.vertex_index]; layer.data[l.index].uv = (u, 1-v)
        me.shade_smooth()
        # one normal for the points in the same place, or the seam of each lock shows
        total = {}; key = lambda i: tuple(round(x, 4) for x in self.verts[i])
        for p in me.polygons:
            for i in p.vertices: total[key(i)] = total.get(key(i), V((0, 0, 0))) + p.normal*p.area
        self.normals = [total[key(i)].normalized() if total.get(key(i), V((0, 0, 0))).length > 1e-9 else V((0, 0, 1)) for i in range(len(self.verts))]
        me.normals_split_custom_set_from_vertices(self.normals)
        return me

    def save(self, path, skeleton):
        name = os.path.basename(path)[:-5]; me = self.mesh(name); me.calc_tangents(uvmap='uv')
        side = [(V((0, 1, 0)), V((1, 0, 0)))]*len(self.verts)
        for l in me.loops: side[l.vertex_index] = (l.bitangent.copy(), l.tangent.copy())
        out = [(toG(p), toG(n), uv, toG(b), toG(t)) for p, n, uv, (b, t) in zip(self.verts, self.normals, self.uvs, side)]
        bones = []
        for i, p in enumerate(self.verts):
            # what hangs below the neck follows the back, or it goes through the shoulders when the head turns
            low = min(max((self.head.centre.z-1.2-p.z)/1.8, 0), 1)
            if low < 1: bones.append((i, HEAD, 1-low))
            if low > 0: bones.append((i, SPINE, low))
        tris = [tuple(p.vertices) for p in me.polygons]
        ogre.write(path, out, tris, skeleton, bones, name)

        got = ogre.read(path); sub = got['subs'][0]
        assert got['skeleton'] == skeleton and sub['idx'] == [i for t in tris for i in t] and len(sub['bones']) == len(bones), path
        assert all(abs(a-b) < 1e-4 for x, y in zip(ogre.attr(sub['geom'], 1), out) for a, b in zip(x, y[0])), path
        assert all(abs(math.hypot(*n)-1) < 1e-3 for n in ogre.attr(sub['geom'], 4)), path
        return len(out), len(tris)

if __name__ == '__main__':
    folder = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'mod', 'hair')
    os.makedirs(folder, exist_ok=True)
    for sex in ('male', 'female'):
        head = Head(os.path.join(sys.argv[1], f'saiyan_{sex}.mesh'))
        for name, style in STYLES.items():
            print(sex, name, *Hair(head, style).save(os.path.join(folder, f'ssjhair_{name}_{sex}.mesh'), f'{sex}_skeleton.skeleton'))
