param([string]$ProjectRoot = (Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$source = Join-Path $ProjectRoot 'ArtSource/ActivityReferenceV2'
$output = Join-Path $ProjectRoot 'Assets/Resources/UI/ActivityReferenceV2'
New-Item -ItemType Directory -Force $output | Out-Null
$records = [System.Collections.Generic.List[object]]::new()
function Export-Part($bitmap, $name, $x, $y, $w, $h, $sourceName) {
    $rect = [System.Drawing.Rectangle]::new($x,$y,$w,$h)
    $part = $bitmap.Clone($rect, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try { $part.Save((Join-Path $output ($name+'.png')), [System.Drawing.Imaging.ImageFormat]::Png) } finally { $part.Dispose() }
    $records.Add([pscustomobject]@{name=$name;source=$sourceName;x=$x;y=$y;width=$w;height=$h})
}
foreach ($entry in @(
    @{file='reward-icons.png';cols=4;rows=3;names=@('item_summon_ticket','item_spirit_crystal','item_elixir','item_manuals','item_blade_shard','item_treasure_chest','item_companion_portrait','item_sword','item_crown','item_qilin','item_spirit_orb','item_gold_crystal')},
    @{file='status-icons.png';cols=4;rows=3;names=@('nav_back','nav_help','nav_plus','currency_jade','status_lock','status_claimed','status_notice','progress_empty','progress_filled','progress_connector','ribbon_red','ribbon_purple')}
)) {
    $bitmap = [System.Drawing.Bitmap]::new((Join-Path $source $entry.file))
    try {
        $w=[int]($bitmap.Width/$entry.cols); $h=[int]($bitmap.Height/$entry.rows)
        for($i=0;$i -lt $entry.names.Count;$i++) { Export-Part $bitmap $entry.names[$i] (($i%$entry.cols)*$w) ([int][math]::Floor($i/$entry.cols)*$h) $w $h $entry.file }
    } finally { $bitmap.Dispose() }
}
$bitmap = [System.Drawing.Bitmap]::new((Join-Path $source 'ui-components.png'))
try {
    $parts=@(
        @('panel_login_row',18,125,355,125),@('panel_shop_row',390,125,370,125),@('panel_reward_preview',775,50,395,255),@('slot_reward_gold',1250,80,220,210),
        @('button_claim',70,392,245,110),@('button_claimed',420,392,265,110),@('button_locked',765,392,285,110),@('button_draw_jade',1100,380,410,130),
        @('button_draw_red',15,600,370,130),@('tab_selected',435,610,290,105),@('tab_idle',775,610,290,105),@('title_plaque',1105,610,410,105),
        @('badge_day_jade',55,795,180,180),@('badge_day_red',340,795,180,180),@('balance_bar',585,835,365,95),@('task_entry',985,830,535,105))
    foreach($p in $parts){Export-Part $bitmap $p[0] $p[1] $p[2] $p[3] $p[4] 'ui-components.png'}
} finally {$bitmap.Dispose()}
$bitmap = [System.Drawing.Bitmap]::new((Join-Path $source 'backgrounds.png'))
try {
    Export-Part $bitmap 'background_login' 0 0 503 1024 'backgrounds.png'
    Export-Part $bitmap 'background_lottery' 515 0 508 1024 'backgrounds.png'
    Export-Part $bitmap 'background_shop' 1034 0 502 1024 'backgrounds.png'
} finally {$bitmap.Dispose()}
$records | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $output 'asset-manifest.json')
Write-Output ('Exported '+$records.Count+' independent PNG assets to '+$output)
