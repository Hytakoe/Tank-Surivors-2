. "$PSScriptRoot\icons_lib.ps1"

# 1. Damage: heavy angular artillery shell pointing up-right with crisp diagonal band cutout
Start-Icon "upgrade_dmg"
Add-Poly @(202,54, 138,66, 68,136, 120,188, 190,118)
# Clean diagonal collar cutout separating warhead cone from shell body
Add-Poly @(124,80, 176,132, 164,144, 112,92) $true
# Tail stabilizer fins
Add-Poly @(58,146, 38,166, 58,186, 78,166)
Add-Poly @(70,198, 90,218, 110,198, 90,178)
# Clean inner chevron cutout on body
Add-Poly @(96,142, 114,124, 132,142, 114,160) $true
Save-Icon

# 2. FireRate: three staggered rapid-fire chamfered rounds flying right
Start-Icon "upgrade_rate"
# Top bolt
Add-Poly @(96,52, 194,52, 214,68, 194,84, 96,84, 108,68)
Add-Poly @(42,60, 84,60, 74,76, 42,76)
# Middle bolt (lead)
Add-Poly @(116,112, 200,112, 220,128, 200,144, 116,144, 128,128)
Add-Poly @(58,120, 102,120, 92,136, 58,136)
# Bottom bolt
Add-Poly @(84,172, 182,172, 202,188, 182,204, 84,204, 96,188)
Add-Poly @(42,180, 72,180, 62,196, 42,196)
Save-Icon

# 3. CritChance: sharp 4-point crit star inside chamfered reticle corner brackets
Start-Icon "upgrade_crit"
Add-Poly @(128,44, 148,108, 212,128, 148,148, 128,212, 108,148, 44,128, 108,108)
Add-Poly @(128,102, 154,128, 128,154, 102,128) $true
# Corner brackets
Add-PathStroke @(42,84, 42,56, 56,42, 84,42) 12
Add-PathStroke @(172,42, 200,42, 214,56, 214,84) 12
Add-PathStroke @(42,172, 42,200, 56,214, 84,214) 12
Add-PathStroke @(172,214, 200,214, 214,200, 214,172) 12
Save-Icon

# 4. CritDamage: sharp elongated 4-point primary star + small diagonal secondary spikes (matches CritChance family)
Start-Icon "upgrade_crit_dmg"
Add-Poly @(128,36, 146,100, 182,74, 156,110, 220,128, 156,146, 182,182, 146,156, 128,220, 110,156, 74,182, 100,146, 36,128, 100,110, 74,74, 110,100)
Add-Poly @(128,100, 156,128, 128,156, 100,128) $true
Add-Poly @(128,114, 142,128, 128,142, 114,128)
Save-Icon

# 5. MaxHp: chamfered tactical cross with outer armor frame corners
Start-Icon "upgrade_hp"
Add-Poly @(96,42, 160,42, 160,96, 214,96, 214,160, 160,160, 160,214, 96,214, 96,160, 42,160, 42,96, 96,96)
# Corner chamfers carved inside outer square feel -> crisp recessed cross diamond
Add-Poly @(128,98, 158,128, 128,158, 98,128) $true
Add-Poly @(128,114, 142,128, 128,142, 114,128)
# Top/bottom/left/right chamfered notch lines
Add-Poly @(42,96, 56,96, 42,110) $true
Add-Poly @(214,96, 214,110, 200,96) $true
Add-Poly @(42,160, 42,146, 56,160) $true
Add-Poly @(214,160, 200,160, 214,146) $true
Add-Poly @(96,42, 110,42, 96,56) $true
Add-Poly @(160,42, 160,56, 146,42) $true
Add-Poly @(96,214, 96,200, 110,214) $true
Add-Poly @(160,214, 146,214, 160,200) $true
Save-Icon

# 6. Regen: dual circular repair arcs with sharp arrowheads + center mini cross
Start-Icon "upgrade_regen"
Add-RingArc 128 128 70 -160 128 18
Add-Poly @(184,54, 210,88, 168,94)
Add-RingArc 128 128 70 20 128 18
Add-Poly @(72,202, 46,168, 88,162)
Add-Poly @(116,96, 140,96, 140,116, 160,116, 160,140, 140,140, 140,160, 116,160, 116,140, 96,140, 96,116, 116,116)
Save-Icon

# 7. Armor: angular tactical shield with flat chamfered top & inner chevron cutout
Start-Icon "upgrade_armor"
Add-Poly @(68,42, 188,42, 206,62, 206,128, 178,184, 128,216, 78,184, 50,128, 50,62)
Add-Poly @(84,66, 172,66, 184,78, 184,124, 160,168, 128,188, 96,168, 72,124, 72,78) $true
Add-Poly @(128,90, 164,116, 164,142, 128,116, 92,142, 92,116)
Add-Poly @(128,128, 156,148, 128,172, 100,148)
Save-Icon

# 8. MoveSpeed: triple forward-pointing angular chevrons
Start-Icon "upgrade_speed"
Add-Poly @(38,54, 78,54, 122,128, 78,202, 38,202, 82,128)
Add-Poly @(96,54, 136,54, 180,128, 136,202, 96,202, 140,128)
Add-Poly @(154,54, 190,54, 224,128, 190,202, 154,202, 188,128)
Save-Icon
