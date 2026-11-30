using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// create_architectural_element: the Architecture/Structure/Site tab items that the original set lacks.
    /// element = reference_plane | wall_sweep | wall_reveal | slab_edge | fascia | gutter | roof_by_extrusion |
    ///           wall_foundation | railing | area | stair | toposolid | list_types
    /// </summary>
    public class CreateArchitecturalElementCommand : ExtendedCommandBase
    {
        public override string CommandName => "create_architectural_element";
        public CreateArchitecturalElementCommand(UIApplication uiApp) : base(uiApp, "Create Architectural Element") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var uidoc = app.ActiveUIDocument;
            var doc = uidoc.Document;
            string el = X.Str(p, "element") ?? throw new ArgumentException("element is required");
            el = el.ToLowerInvariant();

            switch (el)
            {
                case "list_types":
                {
                    string forEl = X.Str(p, "forElement", "").ToLowerInvariant();
                    var map = new Dictionary<string, Func<IEnumerable<ElementType>>>
                    {
                        ["wall_sweep"] = () => OfCat(doc, BuiltInCategory.OST_Cornices),
                        ["wall_reveal"] = () => OfCat(doc, BuiltInCategory.OST_Reveals),
                        ["slab_edge"] = () => new FilteredElementCollector(doc).OfClass(typeof(SlabEdgeType)).Cast<ElementType>(),
                        ["fascia"] = () => new FilteredElementCollector(doc).OfClass(typeof(FasciaType)).Cast<ElementType>(),
                        ["gutter"] = () => new FilteredElementCollector(doc).OfClass(typeof(GutterType)).Cast<ElementType>(),
                        ["roof_by_extrusion"] = () => new FilteredElementCollector(doc).OfClass(typeof(RoofType)).Cast<ElementType>(),
                        ["wall_foundation"] = () => new FilteredElementCollector(doc).OfClass(typeof(WallFoundationType)).Cast<ElementType>(),
                        ["railing"] = () => new FilteredElementCollector(doc).OfClass(typeof(RailingType)).Cast<ElementType>(),
                        ["stair"] = () => new FilteredElementCollector(doc).OfClass(typeof(StairsType)).Cast<ElementType>(),
#if REVIT2024_OR_GREATER
                        ["toposolid"] = () => new FilteredElementCollector(doc).OfClass(typeof(ToposolidType)).Cast<ElementType>(),
#endif
                    };
                    var keys = string.IsNullOrEmpty(forEl) ? map.Keys.ToList() : new List<string> { forEl };
                    var res = keys.Where(map.ContainsKey).ToDictionary(k => k, k => map[k]().Select(t => new { typeId = X.L(t.Id), name = t.Name }).ToList());
                    return X.Ok("Available types", res);
                }

                case "reference_plane":
                {
                    var view = X.ViewOrActive(app, p);
                    var a = X.Pt(p["start"]) ?? throw new ArgumentException("start required");
                    var b = X.Pt(p["end"]) ?? throw new ArgumentException("end required");
                    var cut = p["cutVector"] != null ? X.Pt(p["cutVector"]).Normalize() : (view is ViewPlan ? XYZ.BasisZ : view.ViewDirection);
                    string name = X.Str(p, "name");
                    var id = X.Tx(doc, "Reference plane", () =>
                    {
                        var rp = doc.Create.NewReferencePlane(a, b, cut, view);
                        if (name != null) rp.Name = name;
                        return rp.Id;
                    });
                    return X.Ok("Reference plane created.", new { elementId = X.L(id) });
                }

                case "wall_sweep":
                case "wall_reveal":
                {
                    var wall = doc.GetElement(X.Id(X.LongVal(p, "hostId") ?? throw new ArgumentException("hostId (wall) required"))) as Wall
                               ?? throw new ArgumentException("hostId is not a wall");
                    var cat = el == "wall_sweep" ? BuiltInCategory.OST_Cornices : BuiltInCategory.OST_Reveals;
                    var type = TypeById(doc, p) ?? OfCat(doc, cat).FirstOrDefault() ?? throw new InvalidOperationException($"No {el} type loaded.");
                    var info = new WallSweepInfo(el == "wall_sweep" ? WallSweepType.Sweep : WallSweepType.Reveal, X.Bool(p, "vertical", false))
                    {
                        Distance = X.Ft(X.Num(p, "distance") ?? 0),
                        DistanceMeasuredFrom = X.Str(p, "measuredFrom", "base").ToLowerInvariant() == "top" ? DistanceMeasuredFrom.Top : DistanceMeasuredFrom.Base,
                        WallSide = X.Str(p, "side", "exterior").ToLowerInvariant() == "interior" ? WallSide.Interior : WallSide.Exterior,
                        WallOffset = X.Ft(X.Num(p, "offset") ?? 0)
                    };
                    var id = X.Tx(doc, el, () => WallSweep.Create(wall, type.Id, info).Id);
                    return X.Ok($"{el} '{type.Name}' added to wall {X.L(wall.Id)}.", new { elementId = X.L(id) });
                }

                case "slab_edge":
                case "fascia":
                case "gutter":
                {
                    var host = doc.GetElement(X.Id(X.LongVal(p, "hostId") ?? throw new ArgumentException("hostId (floor or roof) required")))
                               ?? throw new ArgumentException("host not found");
                    var near = X.Pt(p["nearPoint"]);
                    var refs = EdgeRefs(host, near, X.Str(p, "edges", near != null ? "nearest" : "outer_top"));
                    if (refs.Count == 0) return X.Fail("No suitable edges found on the host.");
                    var ids = X.Tx(doc, el, () =>
                    {
                        var outIds = new List<long>();
                        if (el == "slab_edge")
                        {
                            var t = (TypeById(doc, p) as SlabEdgeType) ?? new FilteredElementCollector(doc).OfClass(typeof(SlabEdgeType)).Cast<SlabEdgeType>().FirstOrDefault()
                                    ?? throw new InvalidOperationException("No slab edge type loaded.");
                            foreach (var r in refs) outIds.Add(X.L(doc.Create.NewSlabEdge(t, r).Id));
                        }
                        else if (el == "fascia")
                        {
                            var t = (TypeById(doc, p) as FasciaType) ?? new FilteredElementCollector(doc).OfClass(typeof(FasciaType)).Cast<FasciaType>().FirstOrDefault()
                                    ?? throw new InvalidOperationException("No fascia type loaded.");
                            foreach (var r in refs) outIds.Add(X.L(doc.Create.NewFascia(t, r).Id));
                        }
                        else
                        {
                            var t = (TypeById(doc, p) as GutterType) ?? new FilteredElementCollector(doc).OfClass(typeof(GutterType)).Cast<GutterType>().FirstOrDefault()
                                    ?? throw new InvalidOperationException("No gutter type loaded.");
                            foreach (var r in refs) outIds.Add(X.L(doc.Create.NewGutter(t, r).Id));
                        }
                        return outIds;
                    });
                    return X.Ok($"Created {ids.Count} {el}(s).", new { elementIds = ids });
                }

                case "roof_by_extrusion":
                {
                    if (!(p["profile"] is JArray prof) || prof.Count < 2) throw new ArgumentException("profile: 2+ points (mm) in a vertical plane, e.g. a gable outline");
                    var pts = prof.Select(t => X.Pt(t)).ToList();
                    var level = LevelFrom(doc, p) ?? throw new ArgumentException("levelId or levelName required");
                    var roofType = (TypeById(doc, p) as RoofType) ?? new FilteredElementCollector(doc).OfClass(typeof(RoofType)).Cast<RoofType>().First();
                    double start = X.Ft(X.Num(p, "extrusionStart") ?? 0);
                    double end = X.Ft(X.Num(p, "extrusionEnd") ?? throw new ArgumentException("extrusionEnd (mm, depth of the roof) required"));
                    var h = new XYZ(pts.Last().X - pts[0].X, pts.Last().Y - pts[0].Y, 0);
                    if (h.IsZeroLength()) throw new ArgumentException("Profile must span horizontally.");
                    h = h.Normalize();
                    var view = X.ViewOrActive(app, p);
                    var id = X.Tx(doc, "Roof by extrusion", () =>
                    {
                        var rp = doc.Create.NewReferencePlane(pts[0], pts[0] + h * 10, XYZ.BasisZ, view);
                        var ca = new CurveArray();
                        for (int i = 0; i < pts.Count - 1; i++) ca.Append(Line.CreateBound(pts[i], pts[i + 1]));
                        return doc.Create.NewExtrusionRoof(ca, rp, level, roofType, start, end).Id;
                    });
                    return X.Ok("Extrusion roof created.", new { elementId = X.L(id) });
                }

                case "wall_foundation":
                {
                    var t = (TypeById(doc, p) as WallFoundationType) ?? new FilteredElementCollector(doc).OfClass(typeof(WallFoundationType)).Cast<WallFoundationType>().FirstOrDefault()
                            ?? throw new InvalidOperationException("No wall foundation type loaded.");
                    var walls = X.Longs(p["hostIds"]);
                    if (walls.Count == 0) throw new ArgumentException("hostIds (walls) required");
                    var ids = X.Tx(doc, "Wall foundation", () => walls.Select(w => X.L(WallFoundation.Create(doc, t.Id, X.Id(w)).Id)).ToList());
                    return X.Ok($"{ids.Count} wall foundation(s) created.", new { elementIds = ids });
                }

                case "railing":
                {
                    var typeEl = TypeById(doc, p) ?? new FilteredElementCollector(doc).OfClass(typeof(RailingType)).FirstElement() as ElementType
                                 ?? throw new InvalidOperationException("No railing type loaded.");
                    var hostId = X.LongVal(p, "hostId");
                    if (hostId.HasValue)
                    {
                        var pos = X.Str(p, "position", "treads").ToLowerInvariant() == "stringer" ? RailingPlacementPosition.Stringer : RailingPlacementPosition.Treads;
                        var ids = X.Tx(doc, "Railing on stair", () => Railing.Create(doc, X.Id(hostId.Value), typeEl.Id, pos).Select(X.L).ToList());
                        return X.Ok($"{ids.Count} railing(s) added to stair/ramp.", new { elementIds = ids });
                    }
                    if (!(p["path"] is JArray path) || path.Count < 2) throw new ArgumentException("hostId (stair/ramp) or path (2+ points, mm) required");
                    var level = LevelFrom(doc, p) ?? throw new ArgumentException("levelId or levelName required for a path railing");
                    var pts = path.Select(t => X.Pt(t)).Select(q => new XYZ(q.X, q.Y, level.Elevation)).ToList();
                    var loop = new CurveLoop();
                    for (int i = 0; i < pts.Count - 1; i++) loop.Append(Line.CreateBound(pts[i], pts[i + 1]));
                    var rid = X.Tx(doc, "Railing", () => Railing.Create(doc, loop, typeEl.Id, level.Id).Id);
                    return X.Ok("Railing created.", new { elementId = X.L(rid) });
                }

                case "area":
                {
                    var view = X.ViewOrActive(app, p) as ViewPlan;
                    if (view == null || view.ViewType != ViewType.AreaPlan) return X.Fail("Areas need an area plan view (create_annotation_view viewType 'area_plan').");
                    var pts = (p["points"] as JArray)?.Select(t => X.Pt(t)).ToList() ?? new List<XYZ> { X.Pt(p["point"]) ?? throw new ArgumentException("point (inside the boundary) required") };
                    bool tag = X.Bool(p, "tag", true);
                    var ids = X.Tx(doc, "Areas", () =>
                    {
                        var outIds = new List<object>();
                        foreach (var q in pts)
                        {
                            var uv = new UV(q.X, q.Y);
                            var a = doc.Create.NewArea(view, uv);
                            long? tagId = null;
                            if (tag) tagId = X.L(doc.Create.NewAreaTag(view, a, uv).Id);
                            outIds.Add(new { areaId = X.L(a.Id), tagId });
                        }
                        return outIds;
                    });
                    return X.Ok($"{ids.Count} area(s) created.", ids);
                }

                case "stair":
                    return CreateStair(doc, p);

                case "toposolid":
                {
#if REVIT2024_OR_GREATER
                    if (!(p["points"] is JArray arr) || arr.Count < 3) throw new ArgumentException("points: 3+ survey points (mm, with z)");
                    var pts = arr.Select(t => X.Pt(t)).ToList();
                    var level = LevelFrom(doc, p) ?? new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.Elevation).First();
                    var t2 = (TypeById(doc, p) as ToposolidType) ?? new FilteredElementCollector(doc).OfClass(typeof(ToposolidType)).Cast<ToposolidType>().First();
                    var id = X.Tx(doc, "Toposolid", () => Toposolid.Create(doc, pts, t2.Id, level.Id).Id);
                    return X.Ok("Toposolid created.", new { elementId = X.L(id) });
#else
                    return X.Fail("Toposolids need Revit 2024 or later.");
#endif
                }

                default:
                    return X.Fail($"Unknown element '{el}'.");
            }
        }

        private static object CreateStair(Document doc, JObject p)
        {
            Level Lv(string idKey, string nameKey)
            {
                var id = X.LongVal(p, idKey);
                if (id.HasValue) return doc.GetElement(X.Id(id.Value)) as Level;
                var n = X.Str(p, nameKey);
                return n == null ? null : new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().FirstOrDefault(l => l.Name.Equals(n, StringComparison.OrdinalIgnoreCase));
            }
            var baseL = Lv("baseLevelId", "baseLevelName") ?? throw new ArgumentException("baseLevelId/baseLevelName required");
            var topL = Lv("topLevelId", "topLevelName") ?? throw new ArgumentException("topLevelId/topLevelName required");
            if (!(p["runs"] is JArray runs) || runs.Count == 0)
                throw new ArgumentException("runs required: [{start,end,(z)}] plan lines of each run's walking line (mm). z = run base height above base level (default 0 for the first run).");
            double width = X.Ft(X.Num(p, "width") ?? 1000);
            var typeId = X.LongVal(p, "typeId");

            ElementId stairsId;
            var runIds = new List<ElementId>();
            using (var scope = new StairsEditScope(doc, "MCP: Create stair"))
            {
                stairsId = scope.Start(baseL.Id, topL.Id);
                using (var t = new Transaction(doc, "MCP: Stair runs"))
                {
                    t.Start();
                    if (typeId.HasValue) doc.GetElement(stairsId).ChangeTypeId(X.Id(typeId.Value));
                    foreach (JObject r in runs)
                    {
                        double z = baseL.Elevation + X.Ft(r["z"]?.Value<double>() ?? 0);
                        var s = X.Pt(r["start"]); var e = X.Pt(r["end"]);
                        var line = Line.CreateBound(new XYZ(s.X, s.Y, z), new XYZ(e.X, e.Y, z));
                        var run = StairsRun.CreateStraightRun(doc, stairsId, line, StairsRunJustification.Center);
                        run.ActualRunWidth = width;
                        runIds.Add(run.Id);
                    }
                    for (int i = 0; i < runIds.Count - 1; i++)
                    {
                        if (StairsLanding.CanCreateAutomaticLanding(doc, runIds[i], runIds[i + 1]))
                            StairsLanding.CreateAutomaticLanding(doc, runIds[i], runIds[i + 1]);
                    }
                    t.Commit();
                }
                scope.Commit(new WarningSwallower());
            }
            var st = doc.GetElement(stairsId) as Stairs;
            return X.Ok($"Stair created with {runIds.Count} run(s).", new
            {
                stairsId = X.L(stairsId),
                risers = st?.ActualRisersNumber,
                riserHeightMm = st != null ? X.Mm(st.ActualRiserHeight) : 0,
                treadDepthMm = st != null ? X.Mm(st.ActualTreadDepth) : 0
            });
        }

        private static IEnumerable<ElementType> OfCat(Document doc, BuiltInCategory bic) =>
            new FilteredElementCollector(doc).OfCategory(bic).WhereElementIsElementType().Cast<ElementType>();

        private static ElementType TypeById(Document doc, JObject p)
        {
            var id = X.LongVal(p, "typeId");
            return id.HasValue ? doc.GetElement(X.Id(id.Value)) as ElementType : null;
        }

        private static Level LevelFrom(Document doc, JObject p)
        {
            var id = X.LongVal(p, "levelId");
            if (id.HasValue) return doc.GetElement(X.Id(id.Value)) as Level;
            var n = X.Str(p, "levelName");
            return n == null ? null : new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().FirstOrDefault(l => l.Name.Equals(n, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Edge references on the host's top faces: all outer edges, or the one nearest a point.</summary>
        private static List<Reference> EdgeRefs(Element host, XYZ near, string mode)
        {
            var edges = new List<Edge>();
            var ge = host.get_Geometry(new Options { ComputeReferences = true });
            foreach (var go in ge)
            {
                if (!(go is Solid s)) continue;
                foreach (Face f in s.Faces)
                {
                    if (!(f is PlanarFace pf) || pf.FaceNormal.Z < 0.1) continue; // top-ish faces (works for sloped roofs too)
                    var loops = pf.EdgeLoops;
                    if (loops.Size == 0) continue;
                    // outer loop = the longest
                    EdgeArray outer = null; double best = -1;
                    foreach (EdgeArray loop in loops)
                    {
                        double len = 0; foreach (Edge e in loop) len += e.ApproximateLength;
                        if (len > best) { best = len; outer = loop; }
                    }
                    foreach (Edge e in outer) edges.Add(e);
                }
            }
            if (mode == "nearest" && near != null)
            {
                var e = edges.OrderBy(x => x.AsCurve().Distance(near)).FirstOrDefault();
                return e == null ? new List<Reference>() : new List<Reference> { e.Reference };
            }
            // horizontal edges only (roof eaves / slab perimeter)
            return edges.Where(e => { var c = e.AsCurve(); return Math.Abs(c.GetEndPoint(0).Z - c.GetEndPoint(1).Z) < 1e-3; })
                        .Select(e => e.Reference).Where(r => r != null).ToList();
        }
    }
}
