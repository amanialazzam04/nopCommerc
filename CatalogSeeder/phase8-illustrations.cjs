// Original, schematic illustrations of the listed gift contents. Not product photography.
const fs = require('fs');
const path = require('path');
const sharp = require('../.ui-tests/node_modules/sharp');
const dir = path.join(__dirname, 'phase8-art');
fs.mkdirSync(dir, {recursive:true});
const candle = (x,y,s=1) => `<g transform="translate(${x} ${y}) scale(${s})">
<ellipse cx="52" cy="110" rx="53" ry="12" fill="#35483d" opacity=".13"/>
<path d="M7 30 L15 103 Q52 119 89 103 L97 30Z" fill="url(#amber)" stroke="#825a40" stroke-width="2"/>
<ellipse cx="52" cy="30" rx="45" ry="13" fill="#f2dcc0" stroke="#825a40" stroke-width="2"/>
<path d="M52 28v-10" stroke="#554435" stroke-width="3"/><path d="M52 19 Q38 10 53 0 Q65 12 52 19" fill="#e9a34e"/>
<rect x="24" y="55" width="57" height="32" rx="2" fill="#f5f0e8"/><path d="M35 68h34 M39 75h26" stroke="#78927a" stroke-width="2"/>
</g>`;
const oil = (x,y,s=1) => `<g transform="translate(${x} ${y}) scale(${s})">
<rect x="17" y="29" width="54" height="90" rx="13" fill="url(#amber)" stroke="#825a40" stroke-width="2"/>
<rect x="25" y="9" width="38" height="27" rx="4" fill="#35483d"/><path d="M31 13v18m8-18v18m8-18v18m8-18v18" stroke="#78927a"/>
<rect x="23" y="58" width="42" height="35" fill="#f5f0e8"/><path d="M30 71h28m-23 7h18" stroke="#78927a" stroke-width="2"/></g>`;
const book = (x,y,s=1,planner=false) => `<g transform="translate(${x} ${y}) scale(${s}) rotate(-8)">
<rect x="0" y="0" width="108" height="144" rx="5" fill="#526c58"/>
<path d="M9 8v126h94" fill="none" stroke="#a5b49c" stroke-width="2"/>
<path d="M17 134h85v7H17z" fill="#eee4d3"/>
${planner ? '<path d="M25 30h65m-65 17h65m-65 17h65m-65 17h65m-65 17h65" stroke="#dce5d5" stroke-width="2"/>' : '<path d="M37 53q20-26 42-10q-9 22-34 25 M42 70l26-25" fill="none" stroke="#d9dfc9" stroke-width="2"/>'}</g>`;
const cards = (x,y,s=1) => `<g transform="translate(${x} ${y}) scale(${s})">
<rect x="15" y="0" width="62" height="84" rx="4" transform="rotate(13 45 42)" fill="#d6b5a5" stroke="#a98e7d"/>
<rect x="0" y="8" width="62" height="84" rx="4" transform="rotate(-9 30 50)" fill="#f5f0e8" stroke="#b7a591"/>
<path d="M16 49q12-25 29-20q-2 17-22 27 M19 59l21-25" fill="none" stroke="#78927a" stroke-width="2"/></g>`;
const pen = (x,y,s=1) => `<g transform="translate(${x} ${y}) scale(${s}) rotate(17)">
<rect width="12" height="119" rx="5" fill="#35483d"/><path d="M0 117l6 15 6-15" fill="#b79770"/><path d="M10 8v32" stroke="#d6b5a5" stroke-width="3"/></g>`;
const mask = (x,y,s=1) => `<g transform="translate(${x} ${y}) scale(${s})">
<path d="M4 32Q-23 1 0 0 M124 31q27-30 6-31" fill="none" stroke="#b78d82" stroke-width="8"/>
<path d="M0 19Q20 2 58 18Q99 1 124 19Q136 50 107 65Q83 75 61 49Q38 75 12 62Q-7 48 0 19Z" fill="#d6b5a5" stroke="#a58579" stroke-width="2"/>
<path d="M12 25q20-12 43-2m18 0q24-10 43 1" fill="none" stroke="#f1dbcf" stroke-width="3"/></g>`;
const diffuser = (x,y,s=1) => `<g transform="translate(${x} ${y}) scale(${s})">
<path d="M48 7q-9-14 5-24m9 22q-5-12 7-21" fill="none" stroke="#aab6a8" stroke-width="3" stroke-linecap="round"/>
<path d="M18 35Q-4 75 16 96Q51 113 86 96Q106 75 84 35Z" fill="url(#ceramic)" stroke="#78927a" stroke-width="2"/>
<ellipse cx="51" cy="35" rx="33" ry="9" fill="#e1e7db" stroke="#78927a" stroke-width="2"/>
<path d="M24 56q27 10 54 0m-58 10q31 10 62 0m-65 10q34 10 68 0" fill="none" stroke="#a6b6a4" stroke-width="2"/></g>`;
const socks = (x,y,s=1) => `<g transform="translate(${x} ${y}) scale(${s})">
<path d="M14 0h36v56l23 22q8 14-5 22H45L8 74Q0 66 4 55Z" fill="#d6b5a5" stroke="#a58579" stroke-width="2"/>
<path d="M19 9h29m-31 8h31" stroke="#f1dbcf" stroke-width="3"/>
<path d="M44 12h36v50l24 20q10 16-4 23H79L40 78q-8-9-4-20Z" fill="#b99d8e" stroke="#a58579" stroke-width="2"/></g>`;
const throwBlanket = (x,y,s=1) => `<g transform="translate(${x} ${y}) scale(${s})">
<path d="M0 16L98 0l47 23-98 20Z" fill="#b4c2aa" stroke="#78927a" stroke-width="2"/>
<path d="M0 16v39l47 24 98-19V23L47 43Z" fill="#91a58e" stroke="#78927a" stroke-width="2"/>
<path d="M0 36l47 24 98-20 M47 43v36" fill="none" stroke="#667e66" stroke-width="2"/>
<path d="M57 43l77-15m-77 25l77-15" stroke="#c5d1bc" stroke-width="2"/></g>`;
const box = `<path d="M70 386L353 332l310 49-283 64Z" fill="#d5b79e" stroke="#a98e7d" stroke-width="3"/>
<path d="M70 386v88l310 66 283-68v-91l-283 64Z" fill="url(#box)" stroke="#a98e7d" stroke-width="3"/>
<path d="M380 445v95" stroke="#a98e7d" stroke-width="3"/>
<path d="M107 382L354 342l260 40-235 50Z" fill="#f5e9d8" stroke="#bfa38d" stroke-width="2"/>`;
const layouts = {
 '01': candle(200,225,1.35)+oil(418,236,1.2),
 '02': throwBlanket(196,258,2.05)+socks(390,268,1.35),
 '06': book(204,231,1.35)+cards(410,275,1.35),
 '07': candle(198,226,1.35)+mask(378,308,1.65),
 '08': book(209,231,1.4,true)+pen(440,255,1.4),
 '13': book(181,235,1.25)+candle(342,256,1.05)+diffuser(469,263,1.3),
 '15': book(174,240,1.18)+candle(325,260,1.06)+diffuser(451,265,1.4)
};
(async()=>{
 for(const [sku,objects] of Object.entries(layouts)){
  const ribbon = sku==='15' ? '<path d="M303 427l29 6v88l-29-7Z M510 414l25-6v93l-25 6Z" fill="#78927a"/>' : '';
  const svg=`<svg xmlns="http://www.w3.org/2000/svg" width="800" height="800" viewBox="0 0 720 720">
  <defs>
   <linearGradient id="bg" x2="1" y2="1"><stop stop-color="#f8f3ea"/><stop offset="1" stop-color="#e5d7c4"/></linearGradient>
   <linearGradient id="amber"><stop stop-color="#82543a"/><stop offset=".45" stop-color="#be8653"/><stop offset="1" stop-color="#865638"/></linearGradient>
   <linearGradient id="ceramic"><stop stop-color="#a7b9a5"/><stop offset=".45" stop-color="#e0e6d9"/><stop offset="1" stop-color="#9caf9a"/></linearGradient>
   <linearGradient id="box" x2=".9" y2="1"><stop stop-color="#d6b5a5"/><stop offset="1" stop-color="#b4947d"/></linearGradient>
  </defs><rect width="720" height="720" fill="url(#bg)"/>
  <ellipse cx="366" cy="532" rx="292" ry="30" fill="#776c58" opacity=".13"/>
  ${box}${objects}${ribbon}
  <path d="M60 624h600" stroke="#b5a58d" stroke-width="1"/>
  <text x="360" y="657" text-anchor="middle" font-family="Georgia,serif" font-size="18" letter-spacing="3" fill="#35483d">MOODBOX · CONTENTS ILLUSTRATION</text>
  </svg>`;
  fs.writeFileSync(path.join(dir,'MB-GB-'+sku+'.svg'),svg);
  await sharp(Buffer.from(svg)).jpeg({quality:90,mozjpeg:true}).toFile(path.join(dir,'MB-GB-'+sku+'.jpg'));
 }
 console.log('Created 7 original gift-content illustrations.');
})().catch(e=>{console.error(e.message);process.exitCode=1});
