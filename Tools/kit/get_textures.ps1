# Downloads the CC0 textures used by the city kit (ambientCG and Poly Haven) into .work\kit\downloads\tex
$ProgressPreference='SilentlyContinue'; [Net.ServicePointManager]::SecurityProtocol='Tls12'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$d="$PSScriptRoot\..\..\.work\kit\downloads"; $t="$d\tex"; New-Item -ItemType Directory -Force $t,"$d\zip" | Out-Null
$acg1=@('Concrete034','Concrete046','Concrete047A','Concrete048','Concrete042A','Concrete024','Concrete025','Concrete037','Concrete040','Plaster001','Plaster004','Plaster006','Plaster007',
 'PaintedPlaster017','PaintedPlaster015','Bricks090','Bricks101','Bricks105','Bricks103','Bricks086','Bricks104','Marble012','Marble021','Marble014','Travertine003','Travertine009','Granite002B','Granite001B','Granite005B',
 'Tiles132A','Tiles020','Tiles101','Tiles107','Tiles131','CorrugatedSteel005','CorrugatedSteel006A','CorrugatedSteel007A','RoofingTiles012A','RoofingTiles013A','RoofingTiles006','Bark009','Bark007','Bark012','Bark001','Bark010',
 'LeafSet010','LeafSet029','LeafSet023','LeafSet004','LeafSet014','LeafSet019','LeafSet022','LeafSet009','LeafSet021','Grass005','Grass004','Planks012','Planks023A','WoodSiding009','PaintedMetal012','PavingStones138','Rust004','Ground037','Metal032','Marble016')
$acg2=@('Facade001','Facade006','Facade018A','Facade019A','Facade020A','Facade021A','Facade022A','Facade023A','Facade024A','Facade025A')
$ph=@('asbestos_sheet','asbestos_sheet_02','bark_platanus','pine_bark','bark_willow','box_profile_metal_sheet','clay_plaster','clay_roof_tiles','clay_roof_tiles_02','bitumen','preconcrete_wall_001','sandstone_blocks_08','rectangular_facade_tiles','grey_plaster_02','red_plaster_weathered','painted_plaster_wall','plastered_wall_04','plastered_wall','precast_concrete_wall','concrete_wall_008','corrugated_iron','japanese_sycamore','factory_wall','large_sandstone_blocks','stone_tile_wall')
function Acg($id,$res){ $z="$d\zip\${id}_$res-JPG.zip"; if(-not (Test-Path "$t\$id")){ try{ if(-not (Test-Path $z)){ Invoke-WebRequest -UseBasicParsing -Uri "https://ambientcg.com/get?file=${id}_$res-JPG.zip" -OutFile $z -TimeoutSec 120 }
   New-Item -ItemType Directory -Force "$t\$id" | Out-Null; $a=[IO.Compression.ZipFile]::OpenRead($z)
   foreach($e in $a.Entries){ if($e.Name -match '_(Color|NormalGL|Roughness|Displacement|Opacity|Metalness)\.jpg$'){ [IO.Compression.ZipFileExtensions]::ExtractToFile($e,"$t\$id\$($Matches[1]).jpg",$true) } }; $a.Dispose(); "ok $id" }catch{ "FAIL $id $_" } } }
foreach($i in $acg1){ Acg $i '1K' }
foreach($i in $acg2){ Acg $i '2K' }
foreach($n in $ph){ if(-not (Test-Path "$t\$n\Color.jpg")){ try{ New-Item -ItemType Directory -Force "$t\$n" | Out-Null; $f=(Invoke-WebRequest -UseBasicParsing -Uri "https://api.polyhaven.com/files/$n" -TimeoutSec 60).Content | ConvertFrom-Json
   $m=@{'Diffuse'='Color';'nor_gl'='NormalGL';'Rough'='Roughness';'Displacement'='Displacement'}
   foreach($k in $m.Keys){ $u=$f.$k.'1k'.jpg.url; if($u){ Invoke-WebRequest -UseBasicParsing -Uri $u -OutFile "$t\$n\$($m[$k]).jpg" -TimeoutSec 60 } }; "ok $n" }catch{ "FAIL $n $_" } } }
"DONE $((Get-ChildItem $t -Directory).Count) sets"
