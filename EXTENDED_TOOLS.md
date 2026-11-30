# Extended tools (asoshinsky fork)

Version 2.3.0 adds 11 tools to the LuDattilo `revit-mcp-server` fork. They focus on drawing,
detailing, groups and visual feedback. All lengths are in millimetres and use project coordinates.

| Tool | What it does |
|---|---|
| `draw_lines` | Draws detail lines, model lines, room or space separation lines, and area boundary lines. Shapes: segments, 3-point arcs, circles and arcs from a centre, polylines and rectangles. You can set the line style. |
| `manage_line_styles` | Lists, creates and modifies line styles (weight, colour, pattern). Lists and creates line patterns. Lists fill patterns. |
| `place_detail_component` | Lists and places detail components and generic annotation symbols. Supports rotation and line-based components. |
| `create_revision_cloud` | Draws a revision cloud from a rectangle, from polygon points, or around a set of elements. |
| `tag_elements` | Tags any taggable category, by element IDs or by category, and can skip elements already tagged. Works with keynote and material tags. |
| `create_spot_dimension` | Places a spot elevation or spot coordinate on an element face. |
| `manage_groups` | Lists groups and their members. Creates, places, ungroups, swaps type, renames and duplicates groups. `edit_single` changes the members of a group type that has only one instance. |
| `export_view_image` | Exports a view or sheet to PNG and returns the image, so Claude can check its own work. |
| `pick_in_revit` | Asks the user to click an element, several elements, a point or points (with snaps), a face, an edge or a box. Can also read the current selection. |
| `set_category_visibility` | Hides or shows categories and subcategories (`Doors:Swing`) in views or view templates, and lists what is hidden. |
| `create_annotation_view` | Creates drafting views, legends (by duplicating an existing one) and area plans. |

## What the Revit 2024 API cannot do

These limits come from Autodesk. No add-in can get around them.

- **Edit Group mode.** There's no way to add or remove members for every copy of a multi-instance group. `edit_single` only works when the type has one instance.
- **In-place families or Model In-Place.** Workarounds: DirectShape, or a loadable family built in the background.
- **Creating phases.** Keep phases in the template.
- **Creating legends or legend components from scratch.** Legends can only be duplicated from an existing one.
- **Creating or resizing scope boxes.** An existing scope box can be assigned to views.
- **The Linework tool.** Use element or category graphic overrides instead.
- **Attaching wall top or base to a roof or floor.** Added to the API in Revit 2026, so not available in 2024.
- **Interactive UI.** No API for undo/redo, dragging grips, or running sketch mode interactively.
