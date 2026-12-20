"""Re-export one campaign map's art from the map prototype.

Renders the prototype in headless Chrome at 4x (2560x1536) and writes, into
Assets/Art/Maps/<Folder>/:
  map_<prefix>_background.png   ground, roads, houses, props, foundation pits (no wall)
  map_<prefix>_wall_lv0..3.png  the wall alone at each level, transparent
  map_<prefix>_plots.png        the prepared foundation slabs, transparent
and refreshes towerPlots / buildZone / previewTowersByWallLevel, routes (names kept), grid, lights,
fires, beacons, crow perches and props in map_<prefix>_layout.json. Every other field is left as it is.

Usage:  python tools/MapExport/export_map.py 1 Outskirts outskirts
"""
import base64
import html
import json
import os
import pathlib
import re
import subprocess
import sys
import tempfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PROTO = os.path.join(ROOT, "Docs", "Final Project", "Guardian of Dawn - Map Prototype.html")
CHROME = {
    "win32": r"C:\Program Files\Google\Chrome\Application\chrome.exe",
    "darwin": "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
}.get(sys.platform, "google-chrome")

EXPORT_JS = r"""
<script>
// Maps drawn over a painted background (MAPS[i].art): the background is the painting alone, each wall
// layer is the compound for that level (walls, towers, gate, the building inside, flags held still),
// the pads are part of the painting so the plots layer stays empty, and the routes, grid, lights and
// props come from the prototype too.
function exportArt(M,out){const I=ART_IMG[M.id];if(!I||!I.ready)throw new Error('map art not loaded yet');
  const real=drawCompound,flat=()=>({w:M.art.obsW,cx:0,by:0});
  drawCompound=flat;out.background=renderArtTerrain(M,0).toDataURL('image/png');drawCompound=real;
  for(let lv=0;lv<4;lv++){const fx=(renderArtTerrain(M,lv),M.fx);if(lv===0)out.fx={lights:fx.lights,fires:fx.fires,blinks:fx.blinks,perches:fx.perches};
    const c=mkW(),cx=c.getContext('2d');M.fx={lights:[],fires:[],flags:[]};drawCompound(cx,M,lv,I);
    for(const [i,f] of M.fx.flags.entries()){const {x,y,col}=f;line(cx,x,y,x,y-13,'#3a2e24',0.8);circ(cx,x,y-13.3,0.7,'#e8c060');
      const pts=[];for(let k=0;k<=6;k++){const q=k/6;pts.push([x+q*9,y-12.6+Math.sin(i*1.7-q*3)*1.3*q+q*0.8]);}
      poly(cx,pts.concat(pts.map(([px,py])=>[px,py+4.6]).reverse()),col,INK,0.4);}
    out['wall_lv'+lv]=c.toDataURL('image/png');M.fx=fx;}
  out.plots=mkW().toDataURL('image/png');
  const plots=makePlots(M);out.plotData=plots.map(p=>({x:p.x,y:p.y,t:p.t,ox:p.ox||0,oy:p.oy||0}));
  // enemy routes: the smoothed centreline the prototype walks, thinned to a point every 8 px
  exportPaths(M,out);out.gate=M.art.gate;
  out.art=true;}
// Routes (the smoothed centreline the prototype walks, thinned to a point every 8 px), grid and props.
function exportPaths(M,out){
  out.routes=M.routes.map(r=>{const P=r.sm.pts,o=[P[0]];let acc=0;for(let k=1;k<P.length;k++){acc+=Math.hypot(P[k][0]-P[k-1][0],P[k][1]-P[k-1][1]);if(acc>=8||k===P.length-1){o.push(P[k]);acc=0;}}return o;});
  out.grid=M.g.map(r=>r.join(''));
  out.props=(M.props||[]).map(p=>({t:p.t,x:p.x,y:p.y,w:p.w||1,h:p.h||1,block:p.block===undefined?true:!!p.block,name:p.name,text:p.text}));}
setTimeout(()=>{const out={};try{
  const MI=%MAP%-1,M=MAPS[MI];S.map=MI;S.lv=0;M.cells=null;M.plots=null;
  if(M.art){exportArt(M,out);}else{
  const realWall=drawWallP;
  // background: everything except the wall
  drawWallP=function(){};
  const bg=renderTerrain(M,0);out.background=bg.toDataURL('image/png');
  const fx=M.fx;out.fx={lights:fx.lights,fires:fx.fires,blinks:fx.blinks,perches:fx.perches};
  drawWallP=realWall;
  // wall layers: only the wall cells, drawn in the same top-to-bottom order as the terrain pass
  for(let lv=0;lv<4;lv++){const c=mkW(),cx=c.getContext('2d');
    for(let y=0;y<H;y++)for(let x=0;x<W;x++)if(M.g[y][x]==='#')drawWallP(cx,M,x,y,lv);
    out['wall_lv'+lv]=c.toDataURL('image/png');}
  // plots layer: drawFoundation paints on the page's global ctx, so rebind it to our own canvas
  const pc=mkW(),pctx=pc.getContext('2d');
  const drawF=new Function('ctx','return '+drawFoundation.toString())(pctx);
  const plots=makePlots(M);for(const p of plots)drawF(p,0,false,false,false);
  out.plots=pc.toDataURL('image/png');
  out.plotData=plots.map(p=>({x:p.x,y:p.y,t:p.t,ox:p.ox||0,oy:p.oy||0}));
  exportPaths(M,out);
  }
  out.T=T;out.TWA=TWA;out.W=W;out.H=H;out.lvTowers=LV_TOWERS;
}catch(e){out.error=String(e&&e.stack||e);}
const ta=document.createElement('textarea');ta.id='EXPORT_OUT';ta.textContent=JSON.stringify(out);document.body.appendChild(ta);},800);
</script>
"""


def write_paths_layout(layout, data, unit, hu, r4):
    """Routes, grid, lights and props from the prototype. A map drawn over a painted background also gets
    its wall cells around the gate; a grid map has its wall in the grid already."""
    W, H, T = data["W"], data["H"], data["T"]
    pt = lambda x, y: [r4(x / unit), r4(hu - y / unit)]
    names = [r.get("name") for r in layout.get("routes", [])]
    layout["routes"] = [{"name": names[i] if i < len(names) and names[i] else "Hướng %d" % (i + 1),
                         "points": [pt(x, y) for x, y in route]} for i, route in enumerate(data["routes"])]
    # the wall: the 2x2 cells around the gate, so the scene puts its Wall where the routes end
    grid = [list(row) for row in data["grid"]]
    if data.get("gate"):
        gx, gy = int(data["gate"][0] // T), int(data["gate"][1] // T)
        for y in (gy - 1, gy):
            for x in (gx - 1, gx):
                if 0 <= x < W and 0 <= y < H:
                    grid[y][x] = "#"
    layout["grid"] = ["".join(r) for r in grid]
    fx = data["fx"]
    layout["lights"] = [{"pos": pt(l["x"], l["y"]), "radius": r4(l["r"] / unit), "color": l["c"],
                         "intensity": l["a"], "flicker": bool(l.get("f")), "blinkMs": l.get("blink", 0)} for l in fx["lights"]]
    layout["fires"] = [pt(f["x"], f["y"]) for f in fx["fires"]]
    layout["lanterns"] = []
    layout["beacons"] = [{"pos": pt(b["x"], b["y"]), "periodMs": b["p"]} for b in fx["blinks"]]
    amb = layout.get("ambient", {})
    for k in list(amb):
        amb[k] = []
    amb["crowPerches"] = [pt(p["x"], p["y"]) for p in fx["perches"]]
    layout["ambient"] = amb
    layout["props"] = [{"type": p["t"], "name": p["name"], "text": p["text"], "hope": False, "blocksBuilding": p["block"],
                        "rectUnits": [r4(p["x"] / 2), r4(hu - (p["y"] + p["h"]) / 2), r4(p["w"] / 2), r4(p["h"] / 2)]}
                       for p in data["props"]]


def main():
    map_no, folder, prefix = int(sys.argv[1]), sys.argv[2], sys.argv[3]
    out_dir = os.path.join(ROOT, "Assets", "Art", "Maps", folder)
    src = open(PROTO, encoding="utf-8").read()
    if src.count("const SC=2,") != 1:
        sys.exit("prototype no longer declares 'const SC=2,' once; update the exporter")
    src = src.replace("const SC=2,", "const SC=4,")
    src += EXPORT_JS.replace("%MAP%", str(map_no))

    tmp = tempfile.mkdtemp(prefix="mapexport_")
    page = os.path.join(tmp, "export.html")
    open(page, "w", encoding="utf-8").write(src)
    url = pathlib.Path(page).as_uri() + "#map-%d" % map_no
    dom = subprocess.run(
        [CHROME, "--headless=new", "--disable-gpu", "--user-data-dir=" + os.path.join(tmp, "profile"),
         "--window-size=1400,1300", "--virtual-time-budget=20000", "--dump-dom", url],
        capture_output=True, timeout=300).stdout.decode("utf-8", "replace")
    m = re.search(r'<textarea id="EXPORT_OUT">(.*?)</textarea>', dom, re.S)
    if not m:
        sys.exit("export textarea not found in the dumped page")
    data = json.loads(html.unescape(m.group(1)))
    if "error" in data:
        sys.exit("prototype export failed:\n" + data["error"])

    for key in ["background", "wall_lv0", "wall_lv1", "wall_lv2", "wall_lv3", "plots"]:
        png = base64.b64decode(data[key].split(",", 1)[1])
        path = os.path.join(out_dir, "map_%s_%s.png" % (prefix, key))
        open(path, "wb").write(png)
        print("wrote", os.path.relpath(path, ROOT), len(png), "bytes")

    # layout.json: 1 unit = 2 tiles = 2*T prototype px, origin bottom-left, y up
    T, W, H = data["T"], data["W"], data["H"]
    unit = 2 * T
    hu = H * T / unit
    def r4(v):
        v = round(v, 4)
        return int(v) if v == int(v) else v
    plots = data["plotData"]
    layout_path = os.path.join(out_dir, "map_%s_layout.json" % prefix)
    layout = json.load(open(layout_path, encoding="utf-8"))
    layout["towerPlots"] = [{
        "order": i + 1,
        "cell": [p["x"], p["y"]],
        "rectUnits": [r4(p["x"] / 2), r4(hu - (p["y"] + 2) / 2), 1, 1],
        "towerPivot": [r4((p["x"] * T + 16 + p["ox"]) / unit), r4(hu - (p["y"] * T + data["TWA"] + p["oy"]) / unit)],
        "slabCenter": [r4((p["x"] * T + 16 + p["ox"]) / unit), r4(hu - (p["y"] * T + 24 + p["oy"]) / unit)],
        "previewTower": p["t"],
    } for i, p in enumerate(plots)]
    write_paths_layout(layout, data, unit, hu, r4)
    layout["previewTowersByWallLevel"] = [min(n, len(plots)) for n in data["lvTowers"]]
    mask = [["0"] * W for _ in range(H)]
    for p in plots:
        for dy in (0, 1):
            for dx in (0, 1):
                mask[p["y"] + dy][p["x"] + dx] = "1"
    rows = ["".join(r) for r in mask]
    bz = layout.get("buildZone", {})
    bz["tileCounts"] = [4 * len(plots)] * 4
    bz["masksByWallLevel"] = [rows] * 4
    layout["buildZone"] = bz
    with open(layout_path, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(layout, fh, ensure_ascii=False, indent=1)
        fh.write("\n")
    print("updated", os.path.relpath(layout_path, ROOT), "with", len(plots), "plots")


if __name__ == "__main__":
    main()
