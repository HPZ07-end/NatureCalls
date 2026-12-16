"""Local stdio MCP tool for the project's Palace exporter. Set BLENDER to the executable."""
import asyncio
import os
from pathlib import Path
import subprocess
import sys

from mcp import ClientSession, StdioServerParameters
from mcp.client.stdio import stdio_client
from mcp.server.mcpserver import MCPServer

server = MCPServer("Blender Palace")
root = Path(__file__).resolve().parents[2]


@server.tool()
def export_palace() -> str:
    """Run the Palace module builder in a clean background Blender scene."""
    run = subprocess.run([os.environ["BLENDER"], "-b", "--factory-startup", "--python-exit-code", "1",
                          "--python", str(root / "scripts/blender/palace_art.py"), "--", str(root), "--wing"],
                         cwd=root, capture_output=True, text=True, errors="replace", timeout=600)
    log = run.stdout + run.stderr
    if run.returncode or "PALACE_BLENDER_OK" not in log:
        raise RuntimeError(log[-1800:])
    return log[-600:]


async def build():
    params = StdioServerParameters(command=sys.executable, args=[__file__, "serve"],
                                   env={"BLENDER": os.environ["BLENDER"], "PALACE_MODULE": os.getenv("PALACE_MODULE", "")})
    async with stdio_client(params) as streams, ClientSession(*streams) as session:
        await session.initialize()
        response = await session.call_tool("export_palace", {})
        print(response.content[0].text)
        if response.is_error:
            raise SystemExit(1)


if __name__ == "__main__":
    if sys.argv[1:] == ["serve"]:
        server.run(transport="stdio")
    else:
        asyncio.run(build())
