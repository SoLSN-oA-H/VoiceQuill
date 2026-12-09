# VoiceQuill

[日本語](README.md) | [English](README.en.md) | **中文（简体）** | [한국어](README.ko.md)

一个 Windows 应用，让你在浏览器的输入框里像用 `Win + H` 一样使用 Claude Code 的语音输入。把光标放在输入框里，按 `Win + H` 说话，文字就会输入到光标位置。

> [!IMPORTANT]
> ### ⚠ 使用前请务必阅读
> 1. **这是非官方应用。** 与 Anthropic 无关。Claude Code 的界面或行为改变后，可能无法使用。能否以这种方式使用 Claude Code 的功能，请自行确认服务条款
> 2. **需要已安装 Claude Code，并用 claude.ai 账户登录。** 因为用的就是 Claude Code 自带的语音输入（只配置 API 密钥，或使用 Bedrock 等第三方平台时无法使用）
> 3. **语音会发送到 Anthropic 的转写服务。** 这不是只在本机运行的语音识别
> 4. **只支持 Chrome 和 Edge。** 在其他应用中，`Win + H` 仍是 Windows 自带的功能
> 5. **没有代码签名。** 首次启动时 SmartScreen 可能会警告（介意的话，可以从源代码自行构建）
> 6. **Claude Code 的语音输入不支持中文。** 界面有中文，但语音语言只能从它支持的 20 种语言（日语、英语、韩语等）中选择

## 新手入门（3 步）

1. **启动**：运行 `VoiceQuill.exe`，等几秒，直到窗口上方显示“待机中”（窗口可以最小化）
2. **说话**：点击 Chrome 或 Edge 的输入框放好光标，按 **`Win + H`**，等屏幕右下角出现 **“● 录音中”** 后再说话
3. **输入**：再按一次 **`Win + H`**，文字就会输入到光标位置

`Win + H` 不起作用时，可以用 `Ctrl + Alt + F9`。

## 下载

从 [Releases](https://github.com/SoLSN-oA-H/VoiceQuill/releases) 下载 `VoiceQuill.exe` 直接运行（无需安装，64 位 Windows 10/11）。不需要浏览器扩展，也不用改浏览器设置。

需要：Claude Code 2.1.333 或更高版本（Claude 桌面应用自带的，或单独安装的），以及可以使用语音输入的登录。

## 特点

- **直接使用 Claude Code 的语音识别**：识别用的就是 Claude Code 的语音输入，不会换成别的引擎
- **不粘贴**：文字以按键的形式逐字发送。不使用剪贴板，所以已复制的内容不会丢，网站也不会收到“粘贴”
- **不发送**：不会按 Enter。识别结果中的换行会变成空格。发送由你自己来
- **输入法（IME）开着也不会乱**：只在输入期间关闭 IME，输入完再恢复
- **确认输入位置后再输入**：光标不在输入框里时、以及在密码框里，都不会输入。录音中切换到其他窗口会取消，并丢弃识别结果
- **只在浏览器里替换 `Win + H`**：只有 Chrome、Edge 在最前面时才拦截。不改 Windows 的设置。关闭应用就恢复原样
- **提示显示在输入位置所在的显示器**：“录音中”显示在目标窗口所在显示器的右下角。可以拖动，并会记住位置
- **可以选择语音语言**：日语、英语、韩语等 Claude Code 语音输入支持的 20 种语言
- **4 种界面语言，一个 exe**：日本語、中文、English、한국어。无需安装

## 工作原理

1. 启动后，让官方的 Claude Code（`claude.exe`）在看不见的控制台里待命。不加载钩子、插件、工具和 MCP，并在专用的空文件夹里运行
2. 按 `Win + H` 时，向那个控制台连续发送空格键。这和 Claude Code 的“按住空格录音”是同一个操作
3. 再按一次 `Win + H` 就停止发送，录音结束，识别结果进入 Claude Code 的草稿
4. 通过 Claude Code 的“用外部编辑器打开草稿”功能（`Ctrl + G`）取得草稿的文字，并把草稿清空。**草稿不会发送给 Claude**（因为不会按 Enter，也不占用消息额度）
5. 把取得的文字以按键的形式发送到浏览器的输入框

## 须知与已知的限制

- **应用运行期间，在 Chrome、Edge 中无法使用 Windows 自带的语音输入（`Win + H`）。** 想用自带的，请关闭 VoiceQuill
- **网站会把输入的文字当作普通的按键输入。** 如果网站每次输入都会搜索或自动保存，这无法阻止
- 在同一个窗口里换到别的输入框时，会输入到新的位置（只有切换到其他窗口才会取消）
- 按下 `Win + H` 到开始录音大约需要 1 秒。请等“● 录音中”出现后再说话
- 结构特殊的输入框（部分富文本编辑器等）可能无法识别为输入框，这时不会输入
- 已在 Windows 11 和 Edge 上确认可用。Chrome 使用相同的内核，但没有在实机上确认
- IME 的切换使用 Windows 的标准方法（`WM_IME_CONTROL`）。部分输入法可能不起作用

## 保存位置

`%LOCALAPPDATA%\VoiceQuill` 中保存设置（`VoiceQuill.ini`）、传给 Claude Code 的设置（`settings.json`）和运行 Claude Code 用的空文件夹（`work`）。不再使用时，删除这个文件夹和 exe 即可。不使用注册表。

## 构建与测试

- 构建：`.\build.ps1`（只需要 Windows 自带的 .NET Framework 4.8，不需要 SDK）→ `dist\VoiceQuill.exe`
- `VoiceQuill.exe --probe 结果.txt`：不使用麦克风，确认 Claude Code 的启动、草稿的取得与清空
- `.\tools\e2e-test.ps1`：用新的临时配置文件打开 Edge 的测试页，确认输入到光标位置、没有粘贴、没有 Enter、没有提交、IME 恢复（测试用的 Edge 会在最前面显示几秒）

## 支持开发者

- [爱发电](https://afdian.com/a/SoL5noAH)（支付宝・微信支付）
- [Ko-fi](https://ko-fi.com/SoL5noAH)（信用卡・PayPal）

## 许可证

非商业用途可以自由使用、修改、分发。**禁止商业使用。分发修改版时必须公开源代码。**（[LICENSE](LICENSE)）

Claude 和 Claude Code 是 Anthropic 的产品。本应用不是 Anthropic 制作的，也未得到 Anthropic 的认可。
