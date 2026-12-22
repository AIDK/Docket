const D=window.D,$=s=>document.querySelector(s);
const esc=s=>String(s).replace(/[&<>"]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
$('#stats').innerHTML=D.stats.map(s=>`<div><b>${esc(s[0])}</b><span>${esc(s[1])}</span>${s[2]?`<i>${esc(s[2])}</i>`:''}</div>`).join('');
$('#legend').innerHTML=[["Shipped","#00a991",""],["In progress","#f0a43a","now"],["Planned","#9fb0ad","plan"]].map(l=>`<span><u class="${l[2]}" style="background:${l[1]}"></u>${l[0]}</span>`).join('');
// gantt
let h=`<div class="corner"></div>`+D.days.map((d,i)=>`<div class="dh ${i==6?'today':''}">${d}${i==6?'<small>today</small>':''}</div>`).join('');
D.lanes.forEach((l,li)=>{
  const its=D.items.filter(i=>i.lane===li);
  const rows=[];its.forEach(i=>{let r=rows.findIndex(row=>row.every(o=>o.e<i.s||o.s>i.e));if(r<0){rows.push([i]);}else rows[r].push(i);i.row=r<0?rows.length-1:r;});
  const n=Math.max(1,rows.length);
  h+=`<div class="ln" style="grid-row:span ${n}"><i style="background:${l[1]}"></i>${l[0]}</div>`;
  its.forEach(i=>{const bg=i.st==='plan'?'#eef2f1':i.st==='now'?'#f0a43a':l[1];
   h+=`<button class="bar ${i.st}" style="grid-column:${i.s+2}/${i.e+3};grid-row:${'__'+li}+${i.row};background:${bg};--c:${l[1]}" data-id="${i.id}">${i.ic} <b>${esc(i.id)}</b> ${esc(i.t)}</button>`});
});
// resolve rows: compute absolute row index
let cur=2;const base={};D.lanes.forEach((l,li)=>{base[li]=cur;const its=D.items.filter(i=>i.lane===li);cur+=Math.max(1,(Math.max(-1,...its.map(i=>i.row))+1));});
h=h.replace(/grid-row:__(\d+)\+(\d+)/g,(m,li,r)=>`grid-row:${base[li]+ +r}`);
// lane label rows: set explicit starts
h=h.replace(/<div class="ln" style="grid-row:span (\d+)">/g,(m,n)=>m);
$('#gantt').innerHTML=h;
// fix lane label placement
document.querySelectorAll('#gantt .ln').forEach((el,li)=>{el.style.gridRow=`${base[li]} / span ${parseInt(el.style.gridRow.replace('span','').trim())||1}`;el.style.gridColumn='1'});
// gallery
$('#gallery').innerHTML=D.shots.map(s=>`<figure><button data-img="${s[0]}"><img loading="lazy" src="img/${s[0]}" alt="${esc(s[1])}"></button><figcaption>${esc(s[1])}</figcaption></figure>`).join('');
$('#ver').innerHTML=D.ver.map(v=>`<div class="v ${v[0]}"><span>${{ok:'✓',warn:'!',todo:'○'}[v[0]]}</span><p>${esc(v[1])}</p></div>`).join('');
$('#plan').innerHTML=D.plan.map(p=>`<div class="pc"><em>${esc(p[0])}</em><div><b>${esc(p[1])}</b><p>${esc(p[3])}</p></div><u>${p[2]}</u></div>`).join('');
// modal
const modal=$('#modal'),mc=$('#mc');
function open(html){mc.innerHTML=html;modal.hidden=false}
document.addEventListener('click',e=>{
  const b=e.target.closest('.bar');
  if(b){const i=D.items.find(x=>x.id===b.dataset.id);const lbl={done:'Shipped',now:'In progress',plan:'Planned'}[i.st];
   open(`<small class="chip ${i.st}">${lbl}</small><h3>${i.ic} ${esc(i.id)} · ${esc(i.t)}</h3><p class="lead">${esc(i.sum)}</p><ul>${i.pts.map(p=>`<li>${esc(p)}</li>`).join('')}</ul>${i.tests?`<p class="tests">Tests: ${esc(i.tests)}</p>`:''}${i.img?`<img src="img/${i.img}" alt="">`:''}`);return}
  const g=e.target.closest('[data-img]');
  if(g){open(`<img src="img/${g.dataset.img}" alt="">`);return}
  if(e.target===modal||e.target.id==='x')modal.hidden=true;
});
addEventListener('keydown',e=>{if(e.key==='Escape')modal.hidden=true});
