# Extended tools (asoshinsky fork)

Version 2.3.0 adds 25 tools to the LuDattilo `revit-mcp-server` fork, which brings the total to 163. All lengths are in millimetres and use project coordinates.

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
| `modify_geometry` | Trim/extend to corner, extend, set endpoints, split, offset, align (position only), join/unjoin/switch join, cut/uncut, wall join settings, flip, paint/remove paint. |
| `create_opening` | Wall openings, openings in floors/roofs/ceilings (by face or vertical), and shaft openings. |
| `create_architectural_element` | Reference planes, wall sweeps and reveals, slab edges, fascias, gutters, roofs by extrusion, wall foundations, railings, areas, stairs (straight runs with automatic landings) and toposolids. |
| `edit_sketch` | Reads or replaces the boundary sketch of floors, ceilings, roofs and other sketch-based elements. |
| `manage_view_settings` | Callouts, perspective and isometric cameras, scope box assignment, phase and phase filter, detail level, visual style, discipline, scale, underlay. |
| `collaborate` | Worksharing status, sync with central, reload latest, relinquish, element ownership, borrowing. |
| `manage_documents` | Lists, opens, saves, saves as and closes documents, and copies elements or types between projects. |
| `edit_family` | Reads and changes family types, parameters, formulas and values, then reloads the family into the project. |
| `manage_object_styles` | Object Styles settings (line weights, colours, patterns, materials) and subcategories. |
| `project_settings` | Units, project information, global parameters, location and coordinates (read-only), design options (read-only), starting view, keynote reload. |
| `insert_link` | Links Revit and CAD files, imports CAD, places raster images. |
| `run_revit_command` | Starts any built-in Revit command, for steps the API can't do directly. |
| `dimension_tools` | Chain dimensions through grids, wall faces and levels; dimension text overrides. |
| `parts_assemblies` | Creates parts and assemblies, and assembly views with a sheet. |

## What the Revit 2024 API cannot do

These limits come from Autodesk. No add-in can get around them.

- **Edit Group mode.** There's no way to add or remove members for every copy of a multi-instance group. `edit_single` only works when the type has one instance.
- **In-place families or Model In-Place.** Workarounds: DirectShape, or a loadable family built in the background.
- **Creating phases.** Keep phases in the template.
- **Creating legends or legend components from scratch.** Legends can only be duplicated from an existing one.
- **Creating or resizing scope boxes.** An existing scope box can be assigned to views.
- **The Linework tool.** Use element or category graphic overrides instead.
- **Attaching wall top or base to a roof or floor.** Added to the API in Revit 2026, so not available in 2024.
- **Radial and diameter dimensions.** Not exposed in the 2024 API. `run_revit_command` can start the tool for you to finish.
- **Acquire/publish coordinates, Copy/Monitor, coordination review, creating design options.** No API. `run_revit_command` can start the dialogs.
- **Out of scope for this fork:** MEP fittings and system connections, and structural rebar. The API supports them, but they aren't part of architectural work. `send_code_to_revit` can still do them.
- **Interactive UI.** No API for undo/redo, dragging grips, or running sketch mode interactively.
