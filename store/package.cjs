const fs = require('node:fs'), path = require('node:path'), os = require('node:os'), cp = require('node:child_process');
const args = Object.fromEntries(process.argv.slice(2).map(a => {
  const i=a.indexOf('='); return i<0 ? [a.replace(/^--/,''),true] : [a.slice(2,i),a.slice(i+1)];
}));
const test = args.test === true;
const name = test ? 'Wordwell.Dictionary.Development' : args.name;
const publisher = test ? 'CN=WordwellDevelopment' : args.publisher;
const display = test ? 'Wordwell Development' : args.display;
const arch = args.arch || 'x64', version = args.version || '1.4.5.0';
if (!name || !publisher || !display || !['x64','arm64'].includes(arch) || !/^\d+\.\d+\.\d+\.0$/.test(version))
  throw Error('Use --name=... --publisher=... --display=... --arch=x64|arm64 --version=1.4.5.0, or --test for a local package.');
const escape = s => String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&apos;'}[c]));
function run(cmd, args) {
  const p=cp.spawnSync(cmd,args,{stdio:'inherit',windowsHide:true});
  if(p.status!==0)throw Error(cmd+' failed: '+(p.error?.message||p.status));
}
const temp=fs.mkdtempSync(path.join(os.tmpdir(),'wordwell-msix-'));
const stage=path.join(temp,'package'), output=path.resolve(args.output || path.join(__dirname,'out'));
fs.mkdirSync(stage,{recursive:true}); fs.mkdirSync(output,{recursive:true});
run('dotnet',['publish',path.join(__dirname,'../desktop/WordwellDesktop.csproj'),'-c','Release','-r','win-'+arch,
  '--self-contained','true','-p:StorePackage=true','-o',stage]);
fs.cpSync(path.join(__dirname,'assets'),path.join(stage,'Assets'),{recursive:true});
const manifest=`<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
 xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
 xmlns:desktop="http://schemas.microsoft.com/appx/manifest/desktop/windows10"
 xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
 IgnorableNamespaces="uap desktop rescap">
 <Identity Name="${escape(name)}" Publisher="${escape(publisher)}" Version="${version}" ProcessorArchitecture="${arch}" />
 <Properties><DisplayName>Wordwell</DisplayName><PublisherDisplayName>${escape(display)}</PublisherDisplayName><Logo>Assets\\StoreLogo.png</Logo></Properties>
 <Dependencies><TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.19045.0" MaxVersionTested="10.0.26100.0" /></Dependencies>
 <Resources><Resource Language="en-us" /></Resources>
 <Applications><Application Id="Wordwell" Executable="Wordwell.exe" EntryPoint="Windows.FullTrustApplication">
  <uap:VisualElements DisplayName="Wordwell" Description="English dictionary and quick search"
   BackgroundColor="#D9541E" Square150x150Logo="Assets\\Square150x150Logo.png" Square44x44Logo="Assets\\Square44x44Logo.png">
   <uap:DefaultTile Wide310x150Logo="Assets\\Wide310x150Logo.png" />
  </uap:VisualElements>
  <Extensions><desktop:Extension Category="windows.startupTask" Executable="Wordwell.exe" EntryPoint="Windows.FullTrustApplication">
   <desktop:StartupTask TaskId="WordwellStartup" Enabled="false" DisplayName="Wordwell" />
  </desktop:Extension></Extensions>
 </Application></Applications>
 <Capabilities><rescap:Capability Name="runFullTrust" /></Capabilities>
</Package>`;
fs.writeFileSync(path.join(stage,'AppxManifest.xml'),manifest,'utf8');
run('dotnet',['restore',path.join(__dirname,'tools/Tools.csproj')]);
const nuget=process.env.NUGET_PACKAGES || path.join(os.homedir(),'.nuget/packages');
const makeappx=path.join(nuget,'microsoft.windows.sdk.buildtools/10.0.28000.3231/bin/10.0.28000.0/x64/makeappx.exe');
const pkg=path.join(output,'Wordwell-'+(test?'DEV-':'Store-')+arch+'-'+version+'.msix');
if(fs.existsSync(pkg))throw Error('Output already exists: '+pkg);
run(makeappx,['pack','/d',stage,'/p',pkg]);
console.log('Package:',pkg,'Stage:',stage);
