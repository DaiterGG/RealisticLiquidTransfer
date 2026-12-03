# LÖVE shader hot-reload demo

Run the PowerShell launcher from the repository root:

```powershell
.\LovePreview\Run.ps1
```

It uses `..\love-11.5-win64\love.exe` when present, or an installed
`love.exe`. To select another executable, pass
`-LoveExecutable "C:\path\to\love.exe"`.

The preview opens on a black background with 198 drops split evenly between
three liquid types, each at a default radius of 30 px. Liquid colors, opacity,
and material flags are accumulated per drop, so the surface shader is not
limited to three liquid identities. Mixed colors are weighted by their field
contribution, while each drop's density continues to drive the simulation.
Each catalog liquid keeps its own color, opacity, and density; droplets collide
with each other and the tank, and nearby density inversions get a buoyancy-like
push so denser liquid settles below lighter liquid. The bottom controls adjust
drop radius and surface blending.

Click the **Spawn liquid** box to choose a catalog liquid. Existing active
liquids are selected directly; choosing a new one adds a slot without changing
existing drops. Click inside the tank to spawn the selected liquid. Use
**1–9** or **[** and **]** to switch active slots, **+** to add a liquid slot,
and **-** to remove the selected slot.
Uncheck **Surface shader** to see plain drop circles instead. **Space** pauses,
**Backspace** resets, and **R** reloads `shader.glsl`. That file is a LÖVE port
of the mod's merged density-field surface shader and automatically reloads
when saved. `liquid_field.glsl` builds the per-drop density, weighted color,
opacity, material, and velocity fields used by the surface shader.
