-- Headless Neovim test suite for msix_packaging (#44)
vim.opt.runtimepath:prepend(vim.fn.getcwd())

local msix = require("msix_packaging")
local lsp = require("msix_packaging.lsp")
local snippets = require("msix_packaging.snippets")

local passed = 0

local function test(name, fn)
  local ok, err = pcall(fn)
  if not ok then
    io.stderr:write("FAIL: " .. name .. "\n" .. tostring(err) .. "\n")
    os.exit(1)
  end
  passed = passed + 1
  print("PASS: " .. name)
end

test("builds all 5 MSIX fileAssociations with custom schema_dir", function()
  local assocs = lsp.build_file_associations("/opt/msix/schemas")
  assert(#assocs == 5, "Expected 5 file associations")
  assert(assocs[1].pattern == "**/AppxFragment.xml")
  assert(assocs[1].systemId == "/opt/msix/schemas/AppxFragment.xsd")
  assert(assocs[5].pattern == "**/*.msbuildproj")
  assert(assocs[5].systemId == "/opt/msix/schemas/MsixPackaging.Project.xsd")
end)

test("builds LemMinX settings with catalog and validation", function()
  local settings = lsp.build_lemminx_settings("https://shmuelie.github.io/Shmuelie.MSBuild/schemas")
  assert(settings.xml.catalogs[1] == "https://shmuelie.github.io/Shmuelie.MSBuild/schemas/catalog.xml")
  assert(settings.xml.validation.enabled == true)
  assert(settings.xml.validation.schema.enabled == "always")
end)

test("resolves explicit schema_dir override", function()
  local resolved = lsp.resolve_schema_base({ schema_dir = "/custom/schemas/" })
  assert(resolved == "/custom/schemas", "Expected trimmed explicit schema_dir, got: " .. tostring(resolved))
end)

test("loads VS Code-format snippets with all core prefixes", function()
  local all = snippets.load_all()
  local seen = {}
  for _, entry in pairs(all) do
    seen[entry.prefix] = true
  end
  for _, expected in ipairs({ "msixproj", "msixmanifest", "appxfrag", "appxfrag-structured", "msixref", "msixcontent" }) do
    assert(seen[expected], "Missing snippet prefix: " .. expected)
  end
end)

test("setup registers xml filetypes for .msbuildproj and .appxmanifest", function()
  local result = msix.setup({
    schema_dir = "/opt/msix/schemas",
    load_snippets = false,
  })
  assert(result.settings ~= nil)
  assert(vim.filetype.match({ filename = "App.msbuildproj" }) == "xml")
  assert(vim.filetype.match({ filename = "App.msbuildproj.user" }) == "xml")
  assert(vim.filetype.match({ filename = "Package.base.appxmanifest" }) == "xml")
end)

print(string.format("All %d Neovim tests passed.", passed))
