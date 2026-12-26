local lsp = require("msix_packaging.lsp")
local snippets = require("msix_packaging.snippets")
local project = require("msix_packaging.project")
local tasks = require("msix_packaging.tasks")
local dap = require("msix_packaging.dap")

local M = {
  lsp = lsp,
  snippets = snippets,
  project = project,
  tasks = tasks,
  dap = dap,
}

function M.register_filetypes()
  if vim and vim.filetype and type(vim.filetype.add) == "function" then
    vim.filetype.add({
      extension = {
        msbuildproj = "xml",
        appxmanifest = "xml",
      },
      pattern = {
        [".*%.msbuildproj%.user"] = "xml",
        [".*/Package%.base%.appxmanifest"] = "xml",
        [".*/AppxFragment%.xml"] = "xml",
      },
    })
  end
end

function M.setup(opts)
  opts = opts or {}

  if opts.register_filetypes ~= false then
    M.register_filetypes()
  end

  local settings = nil
  if opts.configure_lsp ~= false then
    settings = lsp.configure_lemminx(opts)
  end

  if opts.load_snippets ~= false then
    snippets.register_luasnip()
  end

  if opts.configure_dap == true then
    dap.setup_dap(opts.dap)
  end

  if vim and vim.api and type(vim.api.nvim_create_user_command) == "function" then
    vim.api.nvim_create_user_command("MsixSnippet", function(cmd)
      local expanded = snippets.expand(cmd.args)
      if not expanded then
        vim.notify("Unknown MSIX snippet prefix: " .. tostring(cmd.args), vim.log.levels.WARN)
      end
    end, {
      nargs = 1,
      complete = function()
        return { "msixproj", "msixmanifest", "appxfrag", "appxfrag-structured", "msixref", "msixcontent" }
      end,
      desc = "Expand an Shmuelie.MSBuild.MsixPackaging XML snippet using vim.snippet",
    })

    vim.api.nvim_create_user_command("MsixProperties", function(cmd)
      project.open_property_picker(cmd.args ~= "" and cmd.args or nil)
    end, {
      nargs = "?",
      complete = "file",
      desc = "Inspect and edit MSIX Packaging properties (.msbuildproj / .user)",
    })

    for _, spec in ipairs(tasks.TARGETS) do
      vim.api.nvim_create_user_command(spec.command, function(cmd)
        tasks.run_target(spec.name, {
          configuration = cmd.args ~= "" and cmd.args or opts.configuration,
          properties = spec.properties,
        })
      end, {
        nargs = "?",
        complete = function()
          return { "Debug", "Release" }
        end,
        desc = "MSIX Packaging: " .. spec.display,
      })
    end
  end

  return {
    settings = settings,
  }
end

return M
