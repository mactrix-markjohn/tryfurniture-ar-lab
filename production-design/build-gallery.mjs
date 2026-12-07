import {writeFile} from 'node:fs/promises';
import {sections,screens,byId} from './inventory.mjs';
const web=screens.filter(s=>s.platform==='web').length;
const app=screens.length-web;
const esc=s=>s.replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
const slug=s=>s.toLowerCase().replaceAll(/[^a-z]+/g,'-').replace(/-$/,'');
const image=(s,type)=>`mockups/${s.id}--${type}.png`;
const preview=(s,type)=>`prototype/${s.id}--${type}.html`;
const card=s=>{
  const native=s.platform==='phone';
  const primary=native?'companion':'desktop';
  return `<article class="screen-card" id="${s.id}" data-search="${esc((s.group+' '+s.title+' '+s.purpose).toLowerCase())}">
    <a class="pic" href="${image(s,primary)}" aria-label="Open ${esc(s.title)} mockup"><img loading="lazy" alt="${esc(s.title)} in a ${native?'phone':'desktop'} mockup" src="${image(s,primary)}"></a>
    <section><h3>${esc(s.title)}</h3><p>${esc(s.purpose)}</p>
    <div class="mode"><a href="${image(s,primary)}">${native?'Phone PNG':'Desktop PNG'}</a>${native?'':`<a href="${image(s,'mobile')}">Phone PNG</a>`}<a href="${preview(s,primary)}">UI preview</a>${native?'':`<a href="${preview(s,'mobile')}">Mobile preview</a>`}</div>
    <p class="edges">Next · ${s.next.map(id=>`<a href="#${id}">${esc(byId[id].title)}</a>`).join('')}</p></section></article>`;
};
const html=`<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>TryFurniture · Production design</title><link rel="stylesheet" href="gallery.css"></head>
<body><main class="wrap"><nav class="page-nav"><a class="brand" href="index.html">TryFurniture / Design</a><a href="production-plan.html">Read the production plan</a></nav>
<header class="cover"><section><div class="meta">Production design</div><h1>TryFurniture<br>Screen gallery</h1><p>${web} web screens in desktop and phone layouts. ${app} Unity companion screens. ${web*2+app} PNG mockups.</p><p><a href="#gallery">Browse the screens</a> · <a href="production-plan.html">Review scope and flows</a></p></section><img src="assets/room-wide.webp" alt="TryFurniture sofa, armchair and table arranged in a living room"></header>
<div id="gallery" class="controls"><label class="query">Find a screen <input type="search" id="search" placeholder="Search by title, task or role"></label><div class="pills"><button type="button" data-filter="all" aria-pressed="true">All screens</button>${sections.map(group=>`<button type="button" data-filter="${slug(group.name)}" aria-pressed="false">${esc(group.name)}</button>`).join('')}</div><small id="result" role="status">${screens.length} screens</small></div>
${sections.map(s=>`<section class="gallery-section ${s.platform==='phone'?'unity':''}" data-group="${slug(s.name)}"><div class="section-title"><h2>${esc(s.name)}</h2><small>${s.screens.length} screens</small></div><div class="gallery-grid">${s.screens.map(card).join('')}</div></section>`).join('')}
<footer class="gallery-footer"><a href="production-plan.html">Production plan</a></footer></main><script>
const query=document.querySelector('#search');
const categories=[...document.querySelectorAll('[data-filter]')];
const groups=[...document.querySelectorAll('[data-group]')];
let role='all';
function render(){let total=0;const term=query.value.toLowerCase().trim();
  for(const group of groups){let count=0;for(const card of group.querySelectorAll('article')){const show=(role==='all'||role===group.dataset.group)&&card.dataset.search.includes(term);card.hidden=!show;count+=Number(show);}group.hidden=!count;total+=count;}
  document.querySelector('#result').textContent=total===1?'1 screen':total+' screens';}
query.addEventListener('input',render);
for(const button of categories)button.addEventListener('click',()=>{role=button.dataset.filter;for(const option of categories)option.setAttribute('aria-pressed',String(option===button));render();});
document.querySelectorAll('.edges a').forEach(link=>link.addEventListener('click',()=>{role='all';query.value='';categories.forEach(button=>button.setAttribute('aria-pressed',String(button.dataset.filter==='all')));render();}));
</script></body></html>`;
await writeFile(new URL('index.html',import.meta.url),html);
