const fs = require("fs");
const path = require("node:path");
const root = path.resolve(__dirname, "..");
const output = path.join(root, "dist", "Afterglow.html");
fs.mkdirSync(path.dirname(output), { recursive: true });
const code = require("esbuild").buildSync({
  entryPoints: [path.join(root, "src/game.ts")],
  bundle: true,
  write: false,
  minify: true,
}).outputFiles[0].text;
fs.writeFileSync(
  output,
  fs
    .readFileSync(path.join(root, "src/shell.html"), "utf8")
    .replace(
      "/*GAME*/",
      () =>
        code +
        "\n/*" +
        fs.readFileSync(path.join(root, "node_modules/three/LICENSE"), "utf8") +
        "*/",
    ),
);

console.log("Built", output);
