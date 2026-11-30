import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm, viewIdParam } from "../utils/extendedTool.js";

export function registerTagElementsTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "tag_elements",
    "Tag any taggable elements in a view (doors, windows, furniture, equipment, walls, materials, keynotes...). Give elementIds or categories; " +
      "by default only untagged elements get a tag. Optional tagTypeId (see action 'list_tag_types'; use a keynote tag type for keynotes), leader, orientation, " +
      "offset (mm) from the element's location, tagMode category/material/multicategory. Rooms: use tag_all_rooms.",
    {
      action: z.enum(["tag", "list_tag_types"]).optional(),
      search: z.string().optional().describe("Filter for list_tag_types"),
      viewId: viewIdParam,
      elementIds: z.array(z.number()).optional(),
      categories: z.array(z.string()).optional().describe("e.g. ['Doors','Windows']"),
      onlyUntagged: z.boolean().optional().describe("Default true"),
      tagTypeId: z.number().optional(),
      tagMode: z.enum(["category", "material", "multicategory"]).optional(),
      addLeader: z.boolean().optional(),
      orientation: z.enum(["horizontal", "vertical"]).optional(),
      offset: pointMm.optional().describe("Offset of the tag from the element location, mm"),
    }
  );
}
