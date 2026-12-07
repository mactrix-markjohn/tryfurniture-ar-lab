import {byId} from './inventory.mjs';
import {siteNav,footer,sidebar,params,phone} from './ui.mjs';
import {publicScreens} from './shop.mjs';
import {designerScreens,sellerScreens,adminScreens} from './workspaces.mjs';
import {appScreens} from './companion.mjs';

const screen = byId[params.get('id')] || byId.home;
const app = screen.platform === 'phone';
const render = {...publicScreens,...designerScreens,...sellerScreens,...adminScreens,...appScreens}[screen.id];
if (!render) throw Error('No artwork for '+screen.id);
const separate = ['shared-room','share-unavailable','sell','support','policy','not-found','sign-in','sign-up','reset-password','verify-email','set-password'];
const kind = screen.group === 'Operations' ? 'admin'
  : screen.group === 'Seller workspace' ? 'seller'
  : screen.group === 'Design & client sharing' ? 'designer'
  : screen.group === 'Account & support' ? 'account' : null;
const workspace = kind && !separate.includes(screen.id);
const webContent=()=>`${siteNav()}${workspace?`<div class="layout">${sidebar(kind,screen.id)}<main class="workspace">${render()}</main></div>`:`<main>${render()}</main>`}${footer()}`;
const isPhone = app || phone;
const android = ['app-sign-in-android','app-ar-service'].includes(screen.id);
const frame = isPhone
  ? `<div class="phone-frame ${android?"android":""}"><div class="phone-device ${app?'':'phone-web'}"><div class="island" aria-hidden="true"></div><div class="phone-status">9:41<span>▮▮▮ &nbsp; ▰</span></div>${app?render():`<div class="phone-browser">tryfurniture.com</div><section class="viewport">${webContent()}</section>`}<div class="home-indicator"></div></div></div>`
  : `<div class="device"><div class="browser"><span class="dots"><i></i><i></i><i></i></span><span class="url">tryfurniture.com / ${screen.id==='home'?'':screen.id}</span></div><section class="viewport">${webContent()}</section></div>`;
document.title = screen.title+' | TryFurniture';
document.querySelector('#screen').innerHTML = `<div class="board ${isPhone?'phone-board':''}"><div class="board-head"><span class="board-title">${screen.title}</span><span class="board-group">${app?'Companion':screen.group}</span></div>${frame}<div class="board-foot"><strong>TryFurniture</strong><span>${app?'Unity mobile companion':phone?'Mobile web':'Desktop web'}</span></div></div>`;
