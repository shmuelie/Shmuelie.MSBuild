local M = {}

local function get_plugin_root()
  local info = debug.getinfo(1, "S")
  local source = info and info.source or ""
  if source:sub(1, 1) == "@" then
    source = source:sub(2)
  end
  -- .../ide/neovim/lua/msix_packaging/snippets.lua -> .../ide/neovim
  local root = source:match("^(.*)[/\\]lua[/\\]msix_packaging[/\\]snippets%.lua$")
  return root or "."
end

function M.get_snippets_dir()
  local root = get_plugin_root()
  local sep = root:find("\\", 1, true) and "\\" or "/"
  return root .. sep .. "snippets"
end

function M.load_all()
  local sep = get_plugin_root():find("\\", 1, true) and "\\" or "/"
  local path = M.get_snippets_dir() .. sep .. "msix-packaging.json"
  local file = assert(io.open(path, "r"), "Could not open snippets file: " .. path)
  local content = file:read("*a")
  file:close()
  return vim.json.decode(content)
end

function M.register_luasnip()
  local ok, loader = pcall(require, "luasnip.loaders.from_vscode")
  if ok and loader and type(loader.lazy_load) == "function" then
    loader.lazy_load({ paths = { get_plugin_root() } })
    return true
  end
  return false
end

function M.expand(prefix)
  local all = M.load_all()
  for _, snippet in pairs(all) do
    if snippet.prefix == prefix then
      local body = type(snippet.body) == "table" and table.concat(snippet.body, "\n") or snippet.body
      if vim and vim.snippet and type(vim.snippet.expand) == "function" then
        vim.snippet.expand(body)
        return true
      end
      return body
    end
  end
  return false
end

return M
