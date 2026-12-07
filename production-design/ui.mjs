import {byId} from './inventory.mjs';
export const params = new URLSearchParams(location.search);
export const phone = params.get('device') === 'phone';
const paths = {
  brand:'M3 20V8l9-5 9 5v12M3 8l9 5 9-5M12 13v7',
  search:'M15 15l5 5M17 11a6 6 0 1 1-12 0 6 6 0 0 1 12 0Z',
  bag:'M5 8h14l1 13H4L5 8ZM9 9V6a3 3 0 0 1 6 0v3',
  heart:'M12 20 4 12a4.6 4.6 0 0 1 8-4 4.6 4.6 0 0 1 8 4Z',
  person:'M17 20v-2a5 5 0 0 0-10 0v2M15 8a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z',
  arrow:'M4 12h15m-6-6 6 6-6 6', back:'M20 12H5m6-6-6 6 6 6', chevron:'m9 5 7 7-7 7', close:'m6 6 12 12M18 6 6 18',
  cube:'m12 3 8 4.5v9L12 21l-8-4.5v-9L12 3Zm-8 4.5 8 4.5 8-4.5M12 12v9',
  tune:'M4 6h7m4 0h5M4 12h3m4 0h9M4 18h10m4 0h2M11 4v4m-4 2v4m7 2v4',
  plus:'M12 5v14M5 12h14', minus:'M5 12h14', check:'m5 12 5 5 9-9',
  grid:'M4 4h6v6H4zm10 0h6v6h-6zM4 14h6v6H4zm10 0h6v6h-6z',
  layers:'m3 8 9-5 9 5-9 5-9-5Zm0 4 9 5 9-5m-18 4 9 5 9-5',
  truck:'M3 5h12v13H3zm12 5h4l2 4v4h-6M7 20a2 2 0 1 0 0-4 2 2 0 1 0 0 4Zm11 0a2 2 0 1 0 0-4 2 2 0 1 0 0 4Z',
  camera:'M3 7h4l2-3h6l2 3h4v12H3ZM15 13a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z',
  pin:'M19 10c0 5-7 10-7 10S5 15 5 10a7 7 0 1 1 14 0ZM14 10a2 2 0 1 1-4 0 2 2 0 0 1 4 0Z',
  help:'M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Zm-12-3a3 3 0 0 1 6 0c0 2-3 2-3 4m0 3h.01',
  mail:'M3 5h18v14H3zm1 1 8 7 8-7',
  wallet:'M4 5h15v14H4zm15 5h-6v5h6',
  folder:'M3 6h7l2 3h9v11H3z',
  share:'M12 16V3m-4 4 4-4 4 4M5 12v8h14v-8',
  lock:'M6 10h12v10H6zm3 0V7a3 3 0 0 1 6 0v3',
  alert:'M12 3 2 20h20L12 3Zm0 6v5m0 3h.01',
  expand:'M4 10V4h6m4 0h6v6m0 4v6h-6m-4 0H4v-6',
  rotate:'M5 8a8 8 0 1 1 0 8M5 3v5h5',
  upload:'M12 16V4m-4 4 4-4 4 4M4 16v4h16v-4',
};
export const icon = name => `<span class="icon" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="${paths[name] || paths.chevron}"/></svg></span>`;
export const route = id => `screen.html?id=${id}${phone && byId[id]?.platform==='web' ? '&device=phone' : ''}`;
export const link = (label,id,style='text-link') => `<a href="${route(id)}" class="${style}">${label}</a>`;
export const button = (label,id,style='',symbol='') => id
  ? link(`${symbol?icon(symbol):''}${label}`,id,`btn ${style}`)
  : `<button type="button" class="btn ${style}">${symbol?icon(symbol):''}${label}</button>`;
export const ib = (symbol,label,id) => id ? `<a href="${route(id)}" class="icon-btn" title="${label}" aria-label="${label}">${icon(symbol)}</a>` : `<button class="icon-btn" type="button" aria-label="${label}">${icon(symbol)}</button>`;
export const brand = () => link(`<span class="mark">${icon('brand')}</span>TryFurniture`,'home','brand');
export const img = (name, alt, style='') => `<img class="photo ${style}" src="assets/${name}.webp" alt="${alt}">`;
export const row = (inner,style='') => `<div class="row ${style}">${inner}</div>`;
export const stack = (inner,style='') => `<div class="stack ${style}">${inner}</div>`;
export const card = (inner,style='pad') => `<div class="card ${style}">${inner}</div>`;
export const cols = (a,b,style='') => `<div class="cols ${style}">${a}${b}</div>`;
export const grid = (inner,style='') => `<div class="grid ${style}">${inner}</div>`;
export const wrap = inner => `<div class="wrap">${inner}</div>`;
export const form = inner => `<form class="form">${inner}</form>`;
export const badge = (value,style='') => `<span class="badge ${style}">${value}</span>`;
export const chip = (value,style='',id='') => id ? link(value,id,`chip ${style}`) : `<span class="chip ${style}">${value}</span>`;
export const head = (title,copy='',action='',eyebrow='') => `<header class="head"><div>${eyebrow ? `<div class="label">${eyebrow}</div>`:''}<h1>${title}</h1>${copy?`<p class="lead">${copy}</p>`:''}</div>${action}</header>`;
export const crumbs = text => `<div class="crumb">${text}</div>`;
export const field = (label,value='',type='text',help='') => `<label class="field"><span>${label}</span>${type==='textarea'?`<textarea>${value}</textarea>`:type==='select'?`<select><option>${value}</option></select>`:`<input type="${type}" ${value ? `value="${value}"` : ''}>`}${help?`<small>${help}</small>`:''}</label>`;
export const check = (text,on=true) => `<label class="check"><input type="checkbox" ${on?'checked':''}>${text}</label>`;
export const notice = (title,copy='',style='') => `<div class="notice ${style}">${icon(style==='warn'?'alert':'check')}<div><strong>${title}</strong>${copy?`<p>${copy}</p>`:''}</div></div>`;
export const search = value => `<div class="search">${icon('search')}<span>${value}</span></div>`;
export const list = (headers,rows) => card(`<div class="rows"><div class="list-row table-head">${headers.map(i=>`<span>${i}</span>`).join('')}<span></span></div>${rows.map(items=>`<div class="list-row">${items.map(x=>`<div>${x}</div>`).join('')}</div>`).join('')}</div>`,'');
export const timeline = steps => `<div class="timeline">${steps.map(([title,copy,wait])=>`<div class="${wait?'todo':''}"><i></i><section><strong>${title}</strong><small>${copy}</small></section></div>`).join('')}</div>`;
export const stat = (title,num,detail) => card(`<small>${title}</small><strong>${num}</strong><small>${detail}</small>`,'stat');
export const bar = num => `<div class="meter" role="progressbar" aria-valuenow="${num}"><span style="width:${num}%"></span></div>`;
export const heading = (title,sub='') => `<div><h2>${title}</h2>${sub?`<p style="margin-top:6px">${sub}</p>`:''}</div>`;
export const currency = n => '₦'+n.toLocaleString('en-NG');
export const goods = [
  {file:'armchair',name:'Ames Lounge Chair',seller:'Noko Living',price:185000,size:'83 × 99.8 × 103.5 cm'},
  {file:'sofa',name:'Marza Sofa',seller:'Noko Living',price:425000,size:'215 × 97.3 × 84.4 cm'},
  {file:'table',name:'Aro Coffee Table',seller:'Atelier West',price:95000,size:'110 × 54.9 × 35.7 cm'},
  {file:'lounge',name:'Cove Lounge Chair',seller:'Atelier West',price:225000,size:'86 × 94 × 90 cm'}
];
export const product = (item,id='product') => link(`${img(item.file,item.name)}<div class="pad"><small>${item.seller}</small><h3>${item.name}</h3><div class="price">${currency(item.price)}</div></div>`,id,'card product-card');
export const productGrid = (items=goods,style='four',id='product') => grid(items.map(p=>product(p,id)).join(''),style);
export const thumb = item => img(item.file,item.name,'thumb');
export const listItem = (title,sub='') => `<strong class="item-title">${title}</strong><small>${sub}</small>`;
export const inlineProduct = p => row(thumb(p)+listItem(p.name,p.seller));
export const go = (id,label='Open') => ib('chevron',label,id);
export const viewer = (asset,alt,opts={}) => `<div class="viewer card">${img(asset,alt,opts.tall?'big':'med')}${opts.label?`<div class="viewer-label">${badge(opts.label,'neutral')}</div>`:''}<div class="viewer-tip">${opts.tip||'Drag to orbit · Scroll to zoom'}</div><div class="viewer-tools row">${ib('rotate','Reset view')}${ib('expand','Full screen',opts.link)}</div></div>`;
export const orderLine = (p,qty=1) => `<div class="order-line">${thumb(p)}<div><strong>${p.name}</strong><br><small>${p.seller} · Qty ${qty}</small></div><span class="price">${currency(p.price*qty)}</span></div>`;
export const summary = (footer='') => stack(heading('Order summary')+goods.slice(0,3).map(p=>orderLine(p)).join('')+row('<span>Estimated delivery</span><span>₦18,000</span>','between')+'<hr class="rule">'+row('<strong>Total</strong><strong class="price">₦723,000</strong>','between')+footer,'sm');
export const photoGrid = () => grid(['front','left','back','right'].map(i=>card(`${img(i,i+' view','med')}<div class="pad">${i[0].toUpperCase()+i.slice(1)} view</div>`,'' )).join(''),'four capture-grid');
export const rail = n => `<div class="rail">${['Details','Photos','Review','Fee'].map((s,i)=>`<span ${i===n?'class="on" aria-current="step"':''}>${s}</span>`).join('')}</div>`;
export const siteNav = () => `<nav class="site-nav">${brand()}<div class="site-links">${link('Shop','browse','')}${link('Design a room','projects','')}${link('Sell','sell','')}</div><div class="nav-tools">${ib('search','Search','browse')}${ib('heart','Saved','saved')}${ib('bag','Shopping bag','bag')}${ib('person','Account','profile')}</div></nav>`;
export const footer = () => `<footer class="footer"><span>TryFurniture · Lagos, Nigeria</span><span>${link('Help','support','')} &nbsp; · &nbsp; ${link('Policies','policy','')}</span></footer>`;
export function sidebar(kind,current){
  const menus={
    seller:[['seller-dashboard','Overview','grid'],['seller-listings','Listings','layers'],['seller-inbox','Requests','mail'],['seller-orders','Orders','truck'],['seller-billing','Billing','wallet'],['shop-settings','Shop settings','tune']],
    admin:[['admin-overview','Overview','grid'],['admin-queue','Review queue','cube'],['admin-catalogue','Catalogue','layers'],['admin-sellers','Sellers','person'],['admin-orders','Orders & cases','truck'],['admin-costs','Costs','wallet'],['admin-audit','Audit','lock']],
    account:[['profile','Profile','person'],['orders','Orders','truck'],['saved','Saved','heart'],['addresses','Addresses','pin'],['notifications','Notifications','mail'],['support-inbox','Messages','help']],
    designer:[['projects','Projects','folder'],['project','Room details','cube'],['saved','Saved pieces','heart'],['device-approve','Connect device','share']],
  };
  const parent = {'seller-details':'seller-listings','seller-photos':'seller-listings',capture:'seller-listings','capture-check':'seller-listings','seller-approved':'seller-listings','seller-live':'seller-listings','seller-photo-retry':'seller-listings','seller-review':'seller-listings','seller-fee':'seller-listings','seller-generating':'seller-listings','seller-generation-failed':'seller-listings','seller-status':'seller-listings','seller-edit':'seller-listings','seller-fulfilment':'seller-orders','admin-review':'admin-queue','admin-decision':'admin-queue','admin-seller':'admin-sellers','admin-case':'admin-orders','address-edit':'addresses','order-detail':'orders','return-request':'orders','delete-account':'profile','project-new':'projects','share-settings':'project'}[current] || current;
  return `<aside class="sidebar"><div class="label">${{seller:'Noko Living',admin:'Operations',account:'Your account',designer:'Design studio'}[kind]}</div>${menus[kind].map(([id,title,sym])=>link(icon(sym)+title,id,id===parent?'active':'')).join('')}</aside>`;
}
