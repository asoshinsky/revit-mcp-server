using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json.Linq;

namespace RevitMCPCommandSet.Commands.Extended
{
    /// <summary>
    /// manage_groups: list, members, create, place, ungroup, swap_type, rename_type, duplicate_type,
    /// and edit_single (add/remove members of a group whose type has exactly ONE instance).
    /// Editing multi-instance groups is not possible through the Revit API (no Edit Group mode).
    /// </summary>
    public class ManageGroupsCommand : ExtendedCommandBase
    {
        public override string CommandName => "manage_groups";
        public ManageGroupsCommand(UIApplication uiApp) : base(uiApp, "Manage Groups") { }

        protected override object Run(UIApplication app, JObject p)
        {
            var doc = app.ActiveUIDocument.Document;
            string action = X.Str(p, "action", "list").ToLowerInvariant();

            switch (action)
            {
                case "list":
                {
                    var types = new FilteredElementCollector(doc).OfClass(typeof(GroupType)).Cast<GroupType>()
                        .Select(gt => new
                        {
                            typeId = X.L(gt.Id),
                            name = gt.Name,
                            kind = Kind(gt),
                            instances = gt.Groups.Size,
                            instanceIds = gt.Groups.Cast<Group>().Select(g => X.L(g.Id)).Take(20)
                        })
                        .OrderBy(t => t.kind).ThenBy(t => t.name).ToList();
                    return X.Ok($"{types.Count} group types", types);
                }
                case "members":
                {
                    var g = GetGroup(doc, p);
                    var members = g.GetMemberIds().Select(id => doc.GetElement(id))
                        .Select(e => new { id = X.L(e.Id), category = X.CatName(e), name = e.Name }).ToList();
                    return X.Ok($"Group '{g.GroupType.Name}' has {members.Count} members", new { groupId = X.L(g.Id), typeId = X.L(g.GroupType.Id), members });
                }
                case "create":
                {
                    var ids = X.Longs(p["elementIds"]).Select(X.Id).ToList();
                    if (ids.Count == 0) throw new ArgumentException("elementIds required");
                    string name = X.Str(p, "name");
                    var res = X.Tx(doc, "Create group", () =>
                    {
                        var g = doc.Create.NewGroup(ids);
                        if (name != null) g.GroupType.Name = name;
                        return new { groupId = X.L(g.Id), typeId = X.L(g.GroupType.Id), name = g.GroupType.Name, kind = Kind(g.GroupType) };
                    });
                    return X.Ok($"Created group '{res.name}'.", res);
                }
                case "place":
                {
                    var gt = GetGroupType(doc, p);
                    var pt = X.Pt(p["location"]) ?? throw new ArgumentException("location {x,y,z} (mm) required");
                    double rot = X.Num(p, "rotation") ?? 0;
                    var id = X.Tx(doc, "Place group", () =>
                    {
                        var g = doc.Create.PlaceGroup(pt, gt);
                        if (Math.Abs(rot) > 1e-6)
                            ElementTransformUtils.RotateElement(doc, g.Id, Line.CreateBound(pt, pt + XYZ.BasisZ), rot * Math.PI / 180.0);
                        return g.Id;
                    });
                    return X.Ok($"Placed group '{gt.Name}'.", new { groupId = X.L(id) });
                }
                case "ungroup":
                {
                    var ids = X.Longs(p["groupIds"]);
                    if (ids.Count == 0 && X.LongVal(p, "groupId").HasValue) ids.Add(X.LongVal(p, "groupId").Value);
                    if (ids.Count == 0) throw new ArgumentException("groupIds required");
                    var res = X.Tx(doc, "Ungroup", () =>
                    {
                        var all = new List<long>();
                        foreach (var gid in ids)
                        {
                            var g = doc.GetElement(X.Id(gid)) as Group ?? throw new ArgumentException($"{gid} is not a group instance");
                            all.AddRange(g.UngroupMembers().Select(X.L));
                        }
                        return all;
                    });
                    return X.Ok($"Ungrouped {ids.Count} group(s); {res.Count} elements released.", new { memberIds = res });
                }
                case "swap_type":
                {
                    var gt = GetGroupType(doc, p);
                    var ids = X.Longs(p["groupIds"]);
                    if (ids.Count == 0) throw new ArgumentException("groupIds required");
                    X.Tx(doc, "Swap group type", () =>
                    {
                        foreach (var gid in ids)
                        {
                            var g = doc.GetElement(X.Id(gid)) as Group ?? throw new ArgumentException($"{gid} is not a group instance");
                            g.GroupType = gt;
                        }
                        return 0;
                    });
                    return X.Ok($"{ids.Count} group(s) changed to '{gt.Name}'.");
                }
                case "rename_type":
                {
                    var gt = GetGroupType(doc, p);
                    string name = X.Str(p, "name") ?? throw new ArgumentException("name required");
                    string old = gt.Name;
                    X.Tx(doc, "Rename group type", () => { gt.Name = name; return 0; });
                    return X.Ok($"Renamed '{old}' to '{name}'.");
                }
                case "duplicate_type":
                {
                    var gt = GetGroupType(doc, p);
                    string name = X.Str(p, "name") ?? throw new ArgumentException("name required");
                    var id = X.Tx(doc, "Duplicate group type", () => gt.Duplicate(name).Id);
                    return X.Ok($"Duplicated '{gt.Name}' as '{name}'.", new { typeId = X.L(id) });
                }
                case "edit_single":
                    return EditSingle(doc, p);
                default:
                    return X.Fail($"Unknown action '{action}'. Use list, members, create, place, ungroup, swap_type, rename_type, duplicate_type, edit_single.");
            }
        }

        /// <summary>
        /// Add/remove members of a group whose type has exactly one instance: ungroup, change the
        /// member set, regroup and give the new type the old name. Multi-instance groups are refused,
        /// because doing this to one copy would split it off from the others.
        /// </summary>
        private static object EditSingle(Document doc, JObject p)
        {
            var g = GetGroup(doc, p);
            var gt = g.GroupType;
            int count = gt.Groups.Size;
            if (count != 1)
                return X.Fail($"Group type '{gt.Name}' has {count} instances. The Revit API cannot enter Edit Group mode, " +
                              "so changing one copy would break it away from the others. Options: edit it in Revit yourself, " +
                              "or ungroup/regroup one copy as a NEW type (actions 'ungroup' + 'create').");

            var add = X.Longs(p["addIds"]).Select(X.Id).ToList();
            var remove = new HashSet<long>(X.Longs(p["removeIds"]));
            string name = gt.Name;

            var res = X.Tx(doc, "Edit group members", () =>
            {
                var members = g.UngroupMembers().Where(id => !remove.Contains(X.L(id))).ToList();
                members.AddRange(add.Where(id => !members.Contains(id)));
                if (doc.GetElement(gt.Id) != null && gt.Groups.Size == 0) doc.Delete(gt.Id);
                var ng = doc.Create.NewGroup(members);
                ng.GroupType.Name = name;
                return new { groupId = X.L(ng.Id), typeId = X.L(ng.GroupType.Id), members = members.Count };
            });
            return X.Ok($"Group '{name}' rebuilt with {res.members} members.", res);
        }

        private static string Kind(GroupType gt)
        {
            var bic = (BuiltInCategory)(int)X.L(gt.Category.Id);
            return bic == BuiltInCategory.OST_IOSModelGroups ? "model"
                 : bic == BuiltInCategory.OST_IOSDetailGroups ? "detail"
                 : bic == BuiltInCategory.OST_IOSAttachedDetailGroups ? "attached_detail"
                 : gt.Category.Name;
        }

        private static Group GetGroup(Document doc, JObject p)
        {
            var id = X.LongVal(p, "groupId") ?? throw new ArgumentException("groupId (a placed group instance) is required");
            return doc.GetElement(X.Id(id)) as Group ?? throw new ArgumentException($"{id} is not a group instance");
        }

        private static GroupType GetGroupType(Document doc, JObject p)
        {
            var id = X.LongVal(p, "groupTypeId");
            if (id.HasValue)
                return doc.GetElement(X.Id(id.Value)) as GroupType ?? throw new ArgumentException($"{id} is not a group type");
            string name = X.Str(p, "groupTypeName") ?? throw new ArgumentException("groupTypeId or groupTypeName required");
            return new FilteredElementCollector(doc).OfClass(typeof(GroupType)).Cast<GroupType>()
                .FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"Group type '{name}' not found");
        }
    }
}
