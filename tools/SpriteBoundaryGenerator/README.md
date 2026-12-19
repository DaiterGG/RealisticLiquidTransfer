# Container boundary editor

Run `./tools/SpriteBoundaryGenerator/Run.sh` from the repository root on Linux.
The launcher builds the .NET Framework tool and runs its WinForms editor with
Mono; Mono's WinForms support and `libgdiplus` are required.
The editor lists every PNG in `resources\sprites\containers`. Its first view for
each sprite uses the existing automatic boundary as a starting point; saved
edits are reopened automatically the next time that sprite is selected.
Byte-identical sprites are marked in the list and share one boundary definition,
so editing either duplicate applies the same walls to both in the mod.

- Left-click empty space to add a connected wall point. Click near a wall segment
  to insert a point there.
- Drag a point to move it; right-click a point to remove it.
- The outer wall's first and last points are the opening edges. Editing the
  opening updates those endpoints, and dragging either endpoint updates the
  opening position and width.
- Select **Add inner wall** to create a closed polygon outline. Select an inner
  wall in the list to edit its points; use **Remove wall** to delete it.
  Authored inner walls are added to the existing sprite-detected interior walls.
- Use the **Zoom -** / **Zoom +** buttons or mouse wheel to zoom, **Fit** to
  reset the view, and middle-drag to pan.
- Set the opening toggle, center (`X`, `Y`) and width in source-image pixels.
- Use **Reset to generated** to restore the automatic outline, and **Save** to
  write the edit.

Edits are stored as one versioned JSON file per sprite under
`resources\container-boundaries`. The mod build compiles those files into
`src\Generated\ContainerBoundaries.g.cs`; sprites without an authored file keep
using the automatic alpha-based boundary.
