import os, json
from lib import *
from content import SECTIONS, SPOTS
OUT=os.environ.get("GUIDE_OUT",os.path.join(os.path.dirname(os.path.abspath(__file__)),"..","..","src","Docket.Desktop","Guide")); os.makedirs(OUT,exist_ok=True)
LOGOSVG=LOGO.replace("<svg",'<svg class="logo"',1)
T="How to use Docket"
def rings(sec):
    out=""
    for i,r in enumerate(SPOTS.get(sec["id"],[])):
        if r: out+=f'<i class="ring" data-step="{i}" style="left:{r[0]*100:.2f}%;top:{r[1]*100:.2f}%;width:{r[2]*100:.2f}%;height:{r[3]*100:.2f}%"></i>'
    return out
def stage(sec, cls="shot"):
    if sec.get("shot"):
        more="".join(f'<figure class="more"><figcaption>{esc(cap)}</figcaption>{shot((key,0,0,1,1),cls)}</figure>' for key,cap in sec.get("more",[]))
        return f'<div class="sw" data-sec="{sec["id"]}">{shot(sec["shot"],cls)}{rings(sec)}</div>'+more+(mock(sec["mock_after"]) if sec.get("mock_after") else "")
    return f'<div class="sw nomock" data-sec="{sec["id"]}">{mock(sec["mock"])}</div>'
def steps2(sec):
    sp=SPOTS.get(sec["id"],[])
    return '<ol class="steps">'+"".join(f'<li tabindex="0" data-i="{i}" class="{"has" if i<len(sp) and sp[i] else ""}"><b>{esc(h)}</b><span>{esc(t)}</span></li>' for i,(h,t) in enumerate(sec["steps"]))+'</ol>'
COMMON_CSS="""
*{box-sizing:border-box}html{scroll-behavior:smooth}
.more{margin:18px 0 0}.more figcaption{font-size:13px;letter-spacing:.06em;text-transform:uppercase;opacity:.7;margin:0 0 8px}.sw{position:relative}.ring{position:absolute;border-radius:10px;border:3px solid #ffb020;box-shadow:0 0 0 6px rgba(255,176,32,.25),0 0 0 9999px rgba(0,0,0,.0);opacity:0;transform:scale(1.06);transition:.25s;pointer-events:none}
.ring.on{opacity:1;transform:none}
@media(prefers-reduced-motion:reduce){*{animation:none!important;transition:none!important;scroll-behavior:auto!important}}
"""
HOVER_JS="""
document.querySelectorAll('.steps li').forEach(li=>{const on=v=>{const c=li.closest('[data-card]')||document;const sw=c.querySelector('.sw');if(!sw)return;sw.querySelectorAll('.ring').forEach(r=>r.classList.toggle('on',v&&r.dataset.step===li.dataset.i))};
li.addEventListener('mouseenter',()=>on(true));li.addEventListener('mouseleave',()=>on(false));li.addEventListener('focus',()=>on(true));li.addEventListener('blur',()=>on(false))});
"""
def write(n,css,body,js=""): open(f"{OUT}/{n}.html","w",encoding="utf-8",newline="\n").write(page(T,COMMON_CSS+css,body,js))

# ===== 1 Midnight Spotlight =====
css1=""":root{--bg:#08090a;--surf:#111316;--surf2:#0b0d0f;--tx:#edeef0;--tx2:#cfd5dc;--mut:#9aa3ad;--mut2:#6e7884;--h1a:#fff;--h1b:#8a94a0;--ac:#3ddbb0;--ac2:#7cf5d8;--bd:rgba(255,255,255,.08);--bd2:rgba(255,255,255,.14);--f1:rgba(255,255,255,.05);--glow:rgba(61,219,176,.14);--acb:rgba(61,219,176,.35);--fr1:rgba(124,245,216,.7);--fr2:rgba(59,91,219,.6);--blob:.55;--shadow:0 40px 100px rgba(0,0,0,.6);color-scheme:dark}
[data-theme=light]{--bg:#f6f8f9;--surf:#fff;--surf2:#eef3f4;--tx:#0e1a24;--tx2:#2a3a47;--mut:#55656f;--mut2:#7b8a94;--h1a:#0e1a24;--h1b:#4a6a72;--ac:#0a7f70;--ac2:#076a5e;--bd:rgba(14,26,36,.09);--bd2:rgba(14,26,36,.16);--f1:rgba(14,26,36,.04);--glow:rgba(10,127,112,.12);--acb:rgba(10,127,112,.35);--fr1:rgba(10,127,112,.7);--fr2:rgba(59,91,219,.5);--blob:.22;--shadow:0 30px 70px rgba(14,26,36,.18);color-scheme:light}
.aur i{opacity:var(--blob)!important}.frame{box-shadow:var(--shadow),0 0 100px -40px var(--ac)!important}.tg{all:unset;cursor:pointer;margin-left:10px;width:38px;height:38px;border-radius:10px;border:1px solid var(--bd2);display:grid;place-items:center;background:var(--f1);color:var(--mut)}.tg:hover{border-color:var(--ac);color:var(--ac)}.kbtn{margin-left:auto}

body{margin:0;background:var(--bg);color:var(--tx);font:16px/1.6 "Segoe UI Variable Display","Segoe UI",system-ui,sans-serif}
.aur{position:absolute;inset:0 0 auto 0;height:760px;overflow:hidden;z-index:-1}.aur i{position:absolute;border-radius:50%;filter:blur(90px);opacity:.55;animation:fl 16s ease-in-out infinite alternate}
.aur i:nth-child(1){width:520px;height:520px;background:#0f9d86;left:12%;top:-120px}.aur i:nth-child(2){width:460px;height:460px;background:#3b5bdb;right:8%;top:-60px;animation-delay:-6s}.aur i:nth-child(3){width:380px;height:380px;background:var(--ac);left:46%;top:120px;animation-delay:-11s;opacity:.3}
@keyframes fl{to{transform:translate(70px,50px) scale(1.15)}}
.top{display:flex;align-items:center;gap:12px;max-width:1240px;margin:0 auto;padding:22px 28px}.logo{width:32px;height:32px}.top b{font-size:19px}
.kbtn{all:unset;margin-left:auto;cursor:pointer;display:flex;gap:10px;align-items:center;border:1px solid var(--bd2);background:var(--f1);border-radius:10px;padding:8px 12px;color:var(--mut);font-size:14px}.kbtn:hover{border-color:var(--ac)}
kbd{font:12px "Cascadia Code",Consolas,monospace;border:1px solid var(--bd2);border-bottom-width:2px;border-radius:6px;padding:1px 6px;color:var(--tx2);background:var(--f1)}
.hero{text-align:center;padding:90px 24px 70px;max-width:900px;margin:0 auto}.pill{display:inline-block;border:1px solid var(--acb);color:var(--ac2);border-radius:999px;padding:5px 14px;font-size:13px;background:var(--glow)}
.hero h1{font-size:clamp(44px,7.4vw,92px);line-height:1;margin:22px 0 18px;letter-spacing:-.045em;font-weight:700;background:linear-gradient(180deg,var(--h1a),var(--h1b));-webkit-background-clip:text;background-clip:text;color:transparent}
.hero p{font-size:20px;color:var(--mut);max-width:620px;margin:0 auto}
.chap{max-width:1240px;margin:0 auto;padding:70px 28px;scroll-margin-top:10px}
.head{display:flex;align-items:baseline;gap:16px;margin-bottom:8px}.n{font:600 14px "Cascadia Code",Consolas,monospace;color:var(--ac)}.kk{color:var(--mut2);font-size:13px;letter-spacing:.1em;text-transform:uppercase}
h2{font-size:clamp(30px,4vw,48px);line-height:1.05;margin:0 0 10px;letter-spacing:-.03em}.lead{color:var(--mut);font-size:19px;margin:0 0 30px;max-width:720px}
.row{display:grid;grid-template-columns:minmax(300px,.8fr) 1.5fr;gap:22px;align-items:start}
.card{position:relative;background:var(--surf);border:1px solid var(--bd);border-radius:16px;overflow:hidden}
.card:before{content:"";position:absolute;inset:0;background:radial-gradient(420px circle at var(--mx,50%) var(--my,0%),var(--glow),transparent 60%);opacity:0;transition:.3s;pointer-events:none}.card:hover:before{opacity:1}
.card>*{position:relative}.pad{padding:24px}
.steps{list-style:none;margin:0;padding:0;display:grid;gap:4px;counter-reset:s}
.steps li{counter-increment:s;padding:12px 12px 12px 46px;border-radius:10px;position:relative;cursor:default;outline:0;transition:.2s}
.steps li:before{content:counter(s);position:absolute;left:10px;top:13px;width:26px;height:26px;border-radius:8px;border:1px solid var(--bd2);display:grid;place-items:center;font:600 12px "Cascadia Code",Consolas,monospace;color:var(--ac2)}
.steps li:hover,.steps li:focus{background:var(--f1)}.steps li.has:after{content:"↗";position:absolute;right:12px;top:12px;color:#ffb020;font-size:14px}
.steps b{display:block;font-weight:600}.steps span{color:var(--mut);font-size:15px}
.tip{margin-top:14px;border-top:1px solid var(--bd);padding:14px 14px 0;color:var(--mut);font-size:14.5px}.tip:before{content:"TIP  ";color:var(--ac);font:600 11px "Cascadia Code",Consolas,monospace;letter-spacing:.1em}
.frame{position:relative;border-radius:16px;padding:1px;background:linear-gradient(140deg,var(--fr1),rgba(255,255,255,.06) 40%,var(--fr2));box-shadow:0 40px 100px rgba(0,0,0,.6),0 0 120px -30px rgba(61,219,176,.5)}
.hint{text-align:center;color:var(--mut2);font-size:12.5px;margin-top:8px}.frame .in{background:var(--surf2);border-radius:15px;padding:10px}.shot{width:100%;border-radius:8px;background-repeat:no-repeat;background-size:100% 100%!important}
.nomock .mock-actions,.nomock .mock-faq{background:var(--surf);border-color:rgba(255,255,255,.1);color:var(--tx)}.nomock .mf-q{color:var(--tx)}.nomock .mf-a{color:var(--mut)}.nomock{display:grid;place-items:center;min-height:300px;padding:30px;background:radial-gradient(circle at 50% 40%,var(--glow),transparent 60%)}
#pal{position:fixed;inset:0;background:rgba(0,0,0,.6);backdrop-filter:blur(6px);display:none;z-index:50;padding-top:14vh}#pal.on{display:block}
.pbox{width:min(560px,92vw);margin:0 auto;background:var(--surf);border:1px solid var(--bd2);border-radius:16px;box-shadow:0 40px 100px #000;overflow:hidden}
.pbox input{all:unset;box-sizing:border-box;width:100%;padding:18px 20px;font-size:18px;border-bottom:1px solid var(--bd);color:var(--tx)}.pbox a{display:flex;gap:12px;padding:12px 20px;color:var(--tx2);text-decoration:none}.pbox a.sel,.pbox a:hover{background:var(--glow);color:var(--tx)}.pbox a i{font:normal 12px "Cascadia Code",monospace;color:var(--ac);width:24px}
footer{text-align:center;color:#59626d;padding:60px 0 80px;font-size:14px}
@media(max-width:960px){.row{grid-template-columns:1fr}}
"""
b1='<div class="aur"><i></i><i></i><i></i></div><div class="top">'+LOGOSVG+'<b>Docket</b><button class="kbtn" id="open">Search the guide <kbd>Ctrl</kbd><kbd>K</kbd></button><button class="tg" id="tg" aria-label="Switch light or dark mode" title="Switch light or dark mode"></button></div>'
b1+=f'<header class="hero"><span class="pill">User guide · {len(SECTIONS)} short chapters</span><h1>Master Docket in five minutes.</h1><p>From a dragged email to a paid reminder. Hover any step to see exactly where to look.</p></header>'
for s in SECTIONS:
    b1+=f'<section class="chap" id="{s["id"]}"><div class="head"><span class="n">{s["n"]:02d}</span><span class="kk">{esc(s["kicker"])}</span></div><h2>{esc(s["title"])}</h2><p class="lead">{esc(s["lead"])}</p><div class="row" data-card><div class="card"><div class="pad">{steps2(s)}'
    if s["tip"]: b1+=f'<div class="tip">{esc(s["tip"])}</div>'
    b1+=f'</div></div><div><div class="frame"><div class="in">{stage(s)}</div></div><div class="hint">{"Click the screenshot to see it full size" if s.get("shot") else ""}</div></div></div></section>'
b1+='<footer>Docket keeps everything on your computer. Nothing is sent anywhere.</footer><div id="pal"><div class="pbox"><input id="pi" placeholder="Jump to a chapter…" autocomplete="off"><div id="pl">'+"".join(f'<a href="#{s["id"]}"><i>{s["n"]:02d}</i>{esc(s["title"])}</a>' for s in SECTIONS)+'</div></div></div>'
js1=HOVER_JS+"""
document.querySelectorAll('.card').forEach(c=>c.addEventListener('mousemove',e=>{const r=c.getBoundingClientRect();c.style.setProperty('--mx',(e.clientX-r.left)+'px');c.style.setProperty('--my',(e.clientY-r.top)+'px')}));
const tg=document.getElementById('tg'),root=document.documentElement;
const SUN='<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M2 12h2M20 12h2M5 5l1.5 1.5M17.5 17.5L19 19M5 19l1.5-1.5M17.5 6.5L19 5"/></svg>',MOON='<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M20 14.5A8 8 0 019.5 4a8 8 0 1010.5 10.5z"/></svg>';
let th=null;try{th=localStorage.getItem('docket-guide-theme')}catch(e){}
if(!th)th=matchMedia('(prefers-color-scheme: light)').matches?'light':'dark';
function setT(t){th=t;root.setAttribute('data-theme',t);tg.innerHTML=t==='light'?MOON:SUN;try{localStorage.setItem('docket-guide-theme',t)}catch(e){}}
tg.onclick=()=>setT(th==='light'?'dark':'light');setT(th);
const pal=document.getElementById('pal'),pi=document.getElementById('pi'),pl=[...document.querySelectorAll('#pl a')];
function op(){pal.classList.add('on');pi.value='';f();pi.focus()}function cl(){pal.classList.remove('on')}
function f(){const v=pi.value.toLowerCase();let first=true;pl.forEach(a=>{const m=!v||a.textContent.toLowerCase().includes(v)||document.querySelector(a.getAttribute('href')).textContent.toLowerCase().includes(v);a.style.display=m?'':'none';a.classList.toggle('sel',m&&first);if(m)first=false})}
pi.oninput=f;document.getElementById('open').onclick=op;pal.onclick=e=>{if(e.target===pal||e.target.closest('a'))cl()};
addEventListener('keydown',e=>{if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='k'){e.preventDefault();op()}else if(e.key==='Escape')cl();else if(e.key==='Enter'&&pal.classList.contains('on')){const a=pl.find(a=>a.classList.contains('sel'));if(a){location.hash=a.getAttribute('href');cl()}}});"""
write("how-to",css1,b1,js1)
print("wrote",OUT)