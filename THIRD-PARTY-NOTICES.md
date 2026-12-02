# Third-party notices

X11PRO Console includes the components below. Their respective copyright and
license texts are in [licenses/](licenses/), which accompanies both Windows
downloads.

| Component | License and source |
| --- | --- |
| Microsoft.Web.WebView2 SDK 1.0.4370.26 | BSD-style redistribution terms and Microsoft notices. [NuGet package](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4370.26) |
| React and React DOM | MIT. [React license](https://github.com/facebook/react/blob/main/LICENSE) |
| Radix UI Primitives and Colors | MIT. [Radix Primitives license](https://github.com/radix-ui/primitives/blob/main/LICENSE) |
| Motion and its runtime packages | MIT. [Motion license](https://github.com/motiondivision/motion/blob/main/LICENSE.md) |
| react-zoom-pan-pinch 4.2.0 | MIT. Used for zoom and pan in the product image viewer. Its full copyright and license text is included in the npm notices shipped with both Windows editions. [License at v4.2.0](https://github.com/BetterTyped/react-zoom-pan-pinch/blob/v4.2.0/LICENSE) |
| Lucide icons | ISC and applicable MIT notices. [Lucide licenses](https://github.com/lucide-icons/lucide/blob/main/LICENSE) |
| Inter Variable and IBM Plex Mono (Fontsource Latin WOFF2 builds) | SIL Open Font License 1.1. [Inter](https://github.com/rsms/inter) · [IBM Plex](https://github.com/IBM/plex) |
| dnd-kit, TanStack Virtual, cmdk, react-resizable-panels, Tailwind CSS and other npm packages | The installed dependency list and copyright texts are in [the npm notices](licenses/npm-licenses.txt). Exact dependency versions are pinned in [the lockfile](ui/package-lock.json). The notices identify build-only packages. |
| Inno Setup 7.1.1 | Installer compiler and wrapper by Jordan Russell and Martijn Laan. [Inno Setup license](licenses/inno-setup-LICENSE.txt) |

The Windows downloads contain the WebView2 SDK DLLs. The separately installed
Microsoft Edge WebView2 Evergreen Runtime is available from [Microsoft](https://developer.microsoft.com/microsoft-edge/webview2/).

The K-Snake WebHID page and [OpenMouse mouse-protocol](https://github.com/OpenMouse-Project/mouse-protocol/tree/088b7dd644663602c53ca92027bb995fb3e65d79) (AGPL-3.0-or-later) were references for device report layout. The Windows host implements that layout in C# and has no OpenMouse source or package in its build. The legacy DAT importer reads a file format using its own C# implementation.

The X11PRO Console logo is project artwork. The current interface uses studio
renderings based on user-provided photographs to identify the supported device.
The original v1.0.0 screenshots used the K-Snake product image. Credits and
rights information are in [the product image notice](licenses/product-images-NOTICE.txt).

The v1.1.0 installer and portable ZIP include the built-in Copy and Paste examples. Any historical macro resources retain their original terms.
