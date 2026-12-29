const fs = require('node:fs'), path = require('node:path'), sharp = require('sharp');
const root = fs.existsSync(path.join(__dirname, '../site/icon.svg')) ? path.join(__dirname, '../site') : path.join(__dirname, '..');
const out = path.join(__dirname, 'assets');
fs.mkdirSync(out, {recursive:true});
(async () => {
  const svg = fs.readFileSync(path.join(root, 'icon.svg'));
  for (const size of [44, 50, 150])
    await sharp(svg).resize(size,size).png().toFile(path.join(out, 'Square'+size+'x'+size+'Logo.png'));
  const icon = await sharp(svg).resize(112,112).png().toBuffer();
  await sharp({create:{width:310,height:150,channels:4,background:'#F3EEE3'}})
    .composite([{input:icon,gravity:'centre'}]).png().toFile(path.join(out,'Wide310x150Logo.png'));
  fs.copyFileSync(path.join(out,'Square50x50Logo.png'),path.join(out,'StoreLogo.png'));
})().catch(e=>{console.error(e);process.exitCode=1});
