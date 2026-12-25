. "$PSScriptRoot\icons_lib.ps1"

# 9. TurnSpeed: top-down angular tank turret (horizontal barrel) cleanly separated from curved rotation arcs
Start-Icon "upgrade_turn"
Add-RingArc 128 128 76 -152 104 14
Add-Poly @(180,50, 206,80, 168,88)
Add-RingArc 128 128 76 28 104 14
Add-Poly @(76,206, 50,176, 88,168)
# Turret hull box + horizontal barrel pointing right (clear gap inside arcs!)
Add-Poly @(88,100, 140,100, 150,110, 150,146, 140,156, 88,156, 78,146, 78,110)
Add-Poly @(144,119, 186,119, 186,137, 144,137)
# Crisp center hatch cutout
Add-Poly @(106,118, 126,118, 126,138, 106,138) $true
Save-Icon

# 10. Projectiles: three diverging angular arrows fanning outward from bottom center
Start-Icon "upgrade_proj"
# Center vertical arrow
Add-Poly @(128,40, 156,78, 139,78, 139,174, 117,174, 117,78, 100,78)
# Left angled arrow
Add-Poly @(52,66, 98,74, 86,88, 122,138, 106,150, 70,100, 58,112)
# Right angled arrow
Add-Poly @(204,66, 158,74, 170,88, 134,138, 150,150, 186,100, 198,112)
# Shared base muzzle block
Add-Poly @(102,186, 154,186, 168,200, 154,214, 102,214, 88,200)
Save-Icon

# 11. ProjectileSpeed: sleek high-velocity dart/shell with tapered speed streaks
Start-Icon "upgrade_pspeed"
Add-Poly @(102,94, 172,94, 220,128, 172,162, 102,162, 120,128)
Add-Poly @(38,84, 96,84, 86,102, 38,102)
Add-Poly @(52,119, 108,119, 98,137, 52,137)
Add-Poly @(38,154, 96,154, 86,172, 38,172)
# Nose speed accent
Add-Poly @(132,121, 188,121, 196,128, 188,135, 132,135) $true
Save-Icon

# 12. Pierce: sharp armor-piercing arrow slicing through two vertical barrier plates
Start-Icon "upgrade_pierce"
# Left barrier plate (split top & bottom)
Add-Poly @(88,42, 110,42, 110,104, 88,104)
Add-Poly @(88,152, 110,152, 110,214, 88,214)
# Right barrier plate (split top & bottom)
Add-Poly @(136,42, 158,42, 158,104, 136,104)
Add-Poly @(136,152, 158,152, 158,214, 136,214)
# Piercing horizontal spear arrow
Add-Poly @(38,116, 178,116, 178,94, 220,128, 178,162, 178,140, 38,140)
Save-Icon

# 13. BlastRadius: jagged shockwave blast star with hollow ring core
Start-Icon "upgrade_blast"
Add-Poly @(128,36, 148,80, 196,60, 176,108, 220,128, 176,148, 196,196, 148,176, 128,220, 108,176, 60,196, 80,148, 36,128, 80,108, 60,60, 108,80)
Add-Circle 128 128 42 $true
Add-Circle 128 128 22
Save-Icon

# 14. MagnetRadius: chamfered horseshoe magnet with angled magnetic field arcs
Start-Icon "upgrade_magnet"
# Left & right arms (U-shape pointing UP with flat chamfered outer corners)
Add-Poly @(62,110, 98,110, 98,158, 110,172, 146,172, 158,158, 158,110, 194,110, 194,170, 158,210, 98,210, 62,170)
# Pole caps (separated by crisp transparent gap)
Add-Poly @(62,82, 98,82, 98,98, 62,98)
Add-Poly @(158,82, 194,82, 194,98, 158,98)
# Field lines arching over center
Add-PathStroke @(106,70, 118,58, 138,58, 150,70) 10
Add-PathStroke @(86,56, 106,40, 150,40, 170,56) 9
Save-Icon

# 15. XpGain: double upward rank chevron insignia over chamfered diamond core
Start-Icon "upgrade_xp"
Add-Poly @(128,38, 206,94, 206,132, 128,76, 50,132, 50,94)
Add-Poly @(128,98, 206,154, 206,192, 128,136, 50,192, 50,154)
Add-Poly @(128,164, 160,190, 128,216, 96,190)
Save-Icon

# 16. ScrapGain: angular hexagonal nut/bolt gear with inner hex cutout
Start-Icon "upgrade_scrap"
Add-Poly @(128,40, 198,80, 198,176, 128,216, 58,176, 58,80)
Add-Poly @(128,88, 162,108, 162,148, 128,168, 94,148, 94,108) $true
# Side corner bevel ticks (industrial scrap plate feel)
Add-Poly @(116,40, 140,40, 140,62, 116,62) $true
Add-Poly @(116,194, 140,194, 140,216, 116,216) $true
Save-Icon

# 17. Fallback / default: clean hollow chamfered diamond enclosing a crisp solid diamond
Start-Icon "upgrade_default"
Add-Poly @(128,40, 216,128, 128,216, 40,128)
Add-Poly @(128,76, 180,128, 128,180, 76,128) $true
Add-Poly @(128,98, 158,128, 128,158, 98,128)
Save-Icon
