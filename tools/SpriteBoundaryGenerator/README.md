# Container boundary editor

Run `.\tools\SpriteBoundaryGenerator\Run.ps1` from the repository root on Windows.
The editor lists every PNG in `resources\sprites\containers`. Its first view for
each sprite uses the existing automatic boundary as a starting point; saved
edits are reopened automatically the next time that sprite is selected.

- Left-click empty space to add a connected wall point. Click near a wall segment
  to insert a point there.
- Drag a point to move it; right-click a point to remove it.
- Use the **Zoom -** / **Zoom +** buttons or mouse wheel to zoom, **Fit** to
  reset the view, and middle-drag to pan.
- Set the opening toggle, center (`X`, `Y`) and width in source-image pixels.
- Use **Reset to generated** to restore the automatic outline, and **Save** to
  write the edit.

Edits are stored as one versioned JSON file per sprite under
`resources\container-boundaries`. The mod build compiles those files into
`src\Generated\ContainerBoundaries.g.cs`; sprites without an authored file keep
using the automatic alpha-based boundary.
