import SwiftUI

/// The top of a page that has no title. Ammy, Albums and Nuzzle have the same
/// file, and a fix to one goes to all three.
///
/// A title's bar does two things there, and on a page without one this does
/// them. An iPad's window has its close, minimize and full screen buttons over
/// the page's first row, so the page starts below them. And rows are blurred
/// where they pass behind the status bar, as Apple's Status bars page asks, or
/// behind a window's buttons. iOS blurs for a bar with something in it, so the
/// bar has the word of `BlurStart`, which nobody sees. For a window's buttons,
/// iPadOS 27 draws a strip with a line under it then, as Settings has there.
/// Behind a status bar iOS 27 blurs by itself. An iPhone on its side has no
/// status bar, and there the word would dim the page's first row. Measured on
/// iOS 26.5 and 27.2 on Dec 30, 2026, with the numbers in Ammy's HISTORY.md.
struct UntitledPageTop: ViewModifier {
    /// Whether the page covers the screen, outside a navigation stack. iPadOS
    /// counts from the window's edge there how far the buttons reach, and in a
    /// stack from the page's own top.
    var coversScreen = false
    /// How far down the window's buttons reach. 0 where a window has none, and on an iPhone.
    @State private var windowButtons: CGFloat = 0
    @Environment(\.verticalSizeClass) private var verticalSizeClass

    /// Whether the bar has the word that makes iOS blur the rows behind it.
    private var hasWord: Bool {
        if #available(iOS 27.0, *) { windowButtons > 0 } else { verticalSizeClass == .regular }
    }

    func body(content: Content) -> some View {
        if #available(iOS 26.0, *) {
            content
                .safeAreaBar(edge: .top, spacing: 0) {
                    Color.clear
                        .frame(height: windowButtons)
                        .overlay(alignment: .bottom) {
                            if hasWord { BlurStart() }
                        }
                }
                // Read out here, because it's how much of the buttons this view
                // is under, and the bar moves everything inside it.
                .onGeometryChange(for: CGFloat.self) { page in
                    let reach = page.containerCornerInsets.topLeading.height
                    return coversScreen ? max(0, reach - page.safeAreaInsets.top) : reach
                } action: { height in
                    windowButtons = height
                    LogFile.writeUnshared("[bar] window buttons reach \(height) pt down")
                }
        } else {
            content
        }
    }
}
