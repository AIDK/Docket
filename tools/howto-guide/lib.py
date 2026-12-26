import base64, html, re
from content import SECTIONS, ICONS
import os
from PIL import Image
SRC=os.environ.get("GUIDE_SHOTS",os.path.join(os.path.dirname(os.path.abspath(__file__)),"..","..","docs","howto-guide","screenshots")+os.sep)
SHOTS = {"dashboard":"dashboard","all":"all-reminders","detail":"detail","settings":"settings","archive":"archive","detail_archived":"detail-archived"}
SHOTDIM={k:Image.open(SRC+f+".png").size for k,f in SHOTS.items() if os.path.exists(SRC+f+".png")}
SHOTS={k:f for k,f in SHOTS.items() if k in SHOTDIM}
LOGO=open(os.path.join(os.path.dirname(os.path.abspath(__file__)),"..","..","assets","branding","docket-icon.svg"),encoding="utf-8").read()
def esc(s): return html.escape(s, quote=True)
def icon(name, size=24, sw=1.8):
    return f'<svg width="{size}" height="{size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="{sw}" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="{ICONS[name]}"/></svg>'
def img_vars():
    out=[]
    for k,f in SHOTS.items():
        b=base64.b64encode(open(SRC+f+".png","rb").read()).decode()
        out.append(f'--img-{k}:url(data:image/png;base64,{b});')
    return ":root{"+"".join(out)+"}"
def shot(spec, cls="shot"):
    k=spec[0]; x,y,w,h=0,0,1,1  # always the full screen, never cropped (user request)
    size=100/w; px=0 if w>=1 else x/(1-w)*100; py=0 if h>=1 else y/(1-h)*100
    W,H=SHOTDIM[k]; ar=(w*W)/(h*H)
    return (f'<div class="{cls}" role="img" aria-label="Screenshot of Docket" data-ar="{ar:.4f}" style="background-image:var(--img-{k});'
            f'background-size:{size:.2f}% auto;background-position:{px:.2f}% {py:.2f}%;aspect-ratio:{ar:.3f}"></div>')
def mock(kind):
    if kind=="snooze":
        return ('<div class="mock-actions"><span class="mk-label">ACTIONS</span><div class="mk-row">'
                '<span class="mk-btn mk-hi">Snooze until tomorrow</span><span class="mk-btn mk-hi">Snooze 3 days</span><span class="mk-btn mk-hi">Snooze 1 week</span>'
                '<span class="mk-btn">Remove snooze</span><span class="mk-btn">Mark as paid</span><span class="mk-btn">Archive</span></div></div>')
    if kind=="toast":
        return ('<div class="mock-toast"><div class="mt-head"><span class="mt-logo">'+LOGO.replace('<svg','<svg width="18" height="18"',1)+'</span>Docket</div>'
                '<div class="mt-title">Payment due today</div><div class="mt-body">Cape Fibre Internet<br><span>Monthly fibre subscription</span></div>'
                '<div class="mt-btns"><span>Snooze</span><span>Mark as paid</span><span>Open Docket</span></div></div>')
    if kind=="regform":
        return ('<div class="mock-reg"><div class="mr-cap">What you will see after dropping an email (example)</div><div class="mr-card"><div class="mr-h">Register this email</div>'
                '<div class="mr-l">FROM THE EMAIL</div><div class="mr-box"><b>Monthly fibre invoice</b><br><span>From <b>Cape Fibre Accounts</b> · Received 11 Dec 2026, 14:00</span></div>'
                '<div class="mr-grid"><div><div class="mr-l">SUPPLIER</div><div class="mr-f">Cape Fibre Internet</div></div>'
                '<div><div class="mr-l">PAYMENT DUE DATE</div><div class="mr-f">2026/12/28</div></div>'
                '<div><div class="mr-l">REMIND ME</div><div class="mr-f">Three days before ⌄</div></div></div>'
                '<div class="mr-hint">You will be reminded on Friday 25 December 2026.</div>'
                '<div class="mr-l">NOTES</div><div class="mr-f mr-n">Pay from the business account.</div>'
                '<div class="mr-btns"><span class="mr-p">Save reminder</span><span class="mr-s">Skip this email</span></div></div></div>')
    if kind=="recurring":
        return ('<div class="mock-reg"><div class="mr-cap">What you will see when you create one (example)</div><div class="mr-card"><div class="mr-h">New recurring reminder</div>'
                '<div class="mr-l">TITLE</div><div class="mr-f">Pay the monthly rent</div>'
                '<div class="mr-grid"><div><div class="mr-l">REPEATS</div><div class="mr-f">Every month ⌄</div></div>'
                '<div><div class="mr-l">ON DAY</div><div class="mr-f">25th ⌄</div></div>'
                '<div><div class="mr-l">REMIND ME</div><div class="mr-f">One day before ⌄</div></div></div>'
                '<div class="mr-hint">Next due Friday 25 December 2026. You will be reminded on Thursday 24 December 2026.</div>'
                '<div class="mr-l">FILES (OPTIONAL)</div><div class="mr-f">lease-agreement.pdf</div>'
                '<div class="mr-btns"><span class="mr-p">Save reminder</span><span class="mr-s">Cancel</span></div></div></div>')
    if kind=="vat":
        return ('<div class="mock-reg"><div class="mr-cap">What you will see after importing (example)</div><div class="mr-card"><div class="mr-h">VAT period 202611</div>'
                '<div class="mr-hint">2 customers need a reminder.</div>'
                '<div class="mr-l">SAME DUE DATE FOR EVERY CUSTOMER (OPTIONAL)</div><div class="mr-f">25 Dec 2026 &nbsp; Apply to all</div>'
                '<div class="mr-l">CUSTOMERS</div><div class="mr-f">(A101) Example Traders (Pty) Ltd &nbsp; 25 Dec 2026 &nbsp; Remove</div>'
                '<div class="mr-f">(B202) Sample Supplies CC &nbsp; 25 Dec 2026 &nbsp; Remove</div>'
                '<div class="mr-btns"><span class="mr-p">Create reminders</span></div></div></div>')
    if kind=="faq":
        return ('<div class="mock-faq"><div class="mf-q">Where is my data?</div><div class="mf-a">In the data folder shown in Settings. It never leaves your PC.</div></div>')
    return ""
def visual(sec, cls="shot"):
    if sec.get("shot"): return shot(sec["shot"], cls)
    return mock(sec["mock"])
def steps_ol(sec, cls="steps"):
    items="".join(f'<li><b>{esc(h)}</b><span>{esc(t)}</span></li>' for h,t in sec["steps"])
    return f'<ol class="{cls}">{items}</ol>'
MOCK_CSS = """
.mock-reg{margin-top:14px}.mr-cap{font:12px system-ui;letter-spacing:.06em;text-transform:uppercase;opacity:.6;margin-bottom:8px}
.mr-card{background:#fafdfc;color:#0e2a47;border:1px solid #e3ecea;border-radius:14px;padding:20px 22px;font-family:"Segoe UI",system-ui,sans-serif;box-shadow:0 20px 50px -24px rgba(0,0,0,.5)}
.mr-h{font:700 22px "Segoe UI",system-ui,sans-serif}.mr-l{font:600 10.5px system-ui;letter-spacing:.08em;color:#5b6b7a;margin:14px 0 6px}
.mr-box{background:#e3f5f1;border-radius:12px;padding:12px 16px;font-size:14px}.mr-box span{color:#46576a}
.mr-grid{display:grid;grid-template-columns:2fr 1fr 1fr;gap:14px}.mr-f{background:#fff;border:1px solid #c9dad7;border-radius:10px;padding:9px 12px;font-size:14px}.mr-n{height:54px}
.mr-hint{font-size:12.5px;color:#5b6b7a;margin-top:6px}.mr-btns{display:flex;gap:10px;margin-top:16px}
.mr-p{background:#0a7f70;color:#fff;border-radius:999px;padding:9px 20px;font-weight:600;font-size:14px}.mr-s{border:1.5px solid #0a7f70;color:#076a5e;border-radius:999px;padding:8px 20px;font-weight:600;font-size:14px}
.mock-actions{background:#fff;border:1px solid #e3ecea;border-radius:16px;padding:22px}
.mk-label{font:600 11px/1 system-ui;letter-spacing:.08em;color:#5b6b7a}
.mk-row{display:flex;flex-wrap:wrap;gap:10px;margin-top:14px}
.mk-btn{border:1.5px solid #0a7f70;color:#076a5e;border-radius:999px;padding:8px 16px;font:600 13px system-ui;background:#fff}
.mk-hi{background:#e3f5f1;box-shadow:0 0 0 3px rgba(10,127,112,.18)}
.mock-toast{width:min(360px,100%);background:#2b2f36;color:#fff;border-radius:10px;padding:14px 16px;box-shadow:0 18px 40px rgba(0,0,0,.28);font-family:"Segoe UI",system-ui,sans-serif}
.mt-head{display:flex;align-items:center;gap:8px;font-size:12px;color:#c9ced6}.mt-logo{display:inline-flex}
.mt-title{font-weight:600;margin-top:10px}.mt-body{margin-top:4px;font-size:14px}.mt-body span{color:#c9ced6;font-size:13px}
.mt-btns{display:flex;gap:8px;margin-top:14px}.mt-btns span{flex:1;text-align:center;background:#454b55;border-radius:5px;padding:7px 4px;font-size:13px}
.mock-faq{background:#fff;border:1px solid #e3ecea;border-radius:16px;padding:22px}.mf-q{font-weight:700;color:#0e2a47}.mf-a{margin-top:6px;color:#46576a}
"""
LB_CSS=".shot{cursor:zoom-in}#lb{position:fixed;inset:0;z-index:99;background:rgba(8,18,30,.88);display:none;overflow:auto;padding:24px;cursor:zoom-out}#lb.on{display:block}#lb .big{width:min(2000px,max(96vw,1400px));margin:0 auto;background-size:100% 100%;background-repeat:no-repeat;border-radius:8px;box-shadow:0 30px 80px #000}#lb small{display:block;text-align:center;color:#cfe4ea;font:13px system-ui;margin-bottom:10px}"
LB_JS="""(function(){var lb=document.createElement('div');lb.id='lb';lb.innerHTML='<small>Click anywhere or press Esc to close</small><div class="big"></div>';document.body.appendChild(lb);
document.addEventListener('click',function(e){var s=e.target.closest('.shot');if(s){var bg=lb.querySelector('.big');bg.style.backgroundImage=s.style.backgroundImage;bg.style.aspectRatio=s.dataset.ar;lb.classList.add('on');lb.scrollTop=0}else if(lb.classList.contains('on')){lb.classList.remove('on')}},true);
document.addEventListener('keydown',function(e){if(e.key==='Escape'&&lb.classList.contains('on')){lb.classList.remove('on');e.stopImmediatePropagation()}},true)})();"""
def page(title, css, body, js=""):
    return (f'<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">'
            f'<title>{esc(title)}</title><style>{img_vars()}{MOCK_CSS}{LB_CSS}{css}</style></head><body>{body}<script>{js}{LB_JS}</script></body></html>')
