import {createServer} from 'node:http';
import {createRequire} from 'node:module';
import {mkdir,readFile,writeFile} from 'node:fs/promises';
import {extname,resolve,sep} from 'node:path';
import {fileURLToPath} from 'node:url';
import {screens,byId} from './inventory.mjs';

const root = fileURLToPath(new URL('.', import.meta.url));
const require = createRequire(import.meta.url);
const {chromium} = require(process.env.PLAYWRIGHT_MODULE || 'playwright');
const types={'.html':'text/html','.css':'text/css','.mjs':'text/javascript','.webp':'image/webp','.png':'image/png'};
const server=createServer(async (request,response)=>{
  const path=resolve(root,'.'+new URL(request.url,'http://localhost').pathname);
  if (!path.startsWith(resolve(root)+sep)) {response.writeHead(403).end();return;}
  try { const bytes=await readFile(path); response.writeHead(200,{'Content-Type':types[extname(path)] || 'application/octet-stream'}).end(bytes); }
  catch {response.writeHead(404).end();}
});
await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
let browser;
const jobs=[];
for (const screen of screens) for(const type of screen.platform==='phone'?['companion']:['desktop','mobile']) {
  if(process.argv.length===2||process.argv.slice(2).includes(screen.id)) jobs.push({screen,type});
}
const name=(id,type)=>`${id}--${type}`;
await mkdir(resolve(root,'prototype'),{recursive:true});
await mkdir(resolve(root,'mockups'),{recursive:true});
try {
  browser=await chromium.launch({channel:'chrome'});
  const worker=async()=>{
    const page=await browser.newPage({viewport:{width:1440,height:1000}});
    let faults=[];
    page.on('pageerror',err=>faults.push(err.message));
    while(jobs.length){
      const {screen,type}=jobs.shift();
      const id=screen.id;
      const size=type==='desktop'?1440:538;
      await page.setViewportSize({width:size,height:1000});
      faults=[];
      await page.goto(`http://127.0.0.1:${server.address().port}/screen.html?id=${id}${type==='mobile'?'&device=phone':''}`);
      await page.locator('.board').waitFor({timeout:7000}).catch(()=>{throw Error(id+': '+faults.join(', '))});
      await page.evaluate(()=>document.fonts.ready);
      const invalid=await page.evaluate(()=>[...document.images].filter(img=>!img.complete||!img.naturalWidth).map(img=>img.src));
      if(invalid.length||faults.length) throw Error(id+': '+[...faults,...invalid].join(', '));
      const horizontal=await page.evaluate(()=>[...document.querySelectorAll('.phone-device,.workspace,.wrap')].filter(x=>x.scrollWidth-x.clientWidth>3).map(x=>[x.className,x.scrollWidth,x.clientWidth]));
      if(horizontal.length) console.log('Overflow:',id,type,JSON.stringify(horizontal));
      const filename=name(id,type);
      await page.locator('.board').screenshot({path:resolve(root,'mockups',filename+'.png'),animations:'disabled'});
      const html=await page.content();
      const offline=html.replace(/<script type="module" src="screen.mjs"><\/script>/,'')
        .replaceAll('src="assets/','src="../assets/')
        .replace('href="design.css"','href="../design.css"')
        .replace(/href="screen.html\?id=([^"&]+)(?:(?:&amp;|&)device=phone)?"/g,(href,target)=>{
          if(!byId[target]) throw Error(id+' link to unknown screen '+target);
          return `href="${name(target,byId[target].platform==='phone'?'companion':href.includes('device=phone')?'mobile':'desktop')}.html"`;
        });
      await writeFile(resolve(root,'prototype',filename+'.html'),offline);
      console.log('Exported',filename);
    }
    await page.close();
  };
  await Promise.all(Array.from({length:4},worker));
} finally {
  await browser?.close();
  server.close();
}
