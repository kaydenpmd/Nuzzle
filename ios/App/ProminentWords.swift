import SwiftUI

extension View {
    /// Gives a prominent button's words iOS's own color where SwiftUI doesn't.
    ///
    /// With Increase Contrast on, dark mode's blue is a light one. The words of
    /// iOS's own buttons are black on it, 9.6 to 1, and SwiftUI leaves them
    /// white, 2.2 to 1. Measured in iOS 27.2 simulators on Dec 26, 2026 (design
    /// library, apple/ios-setup-analytics).
    ///
    /// Goes on the button's label. Ammy, Albums and Nuzzle have the same file,
    /// so a change goes into all three.
    func prominentWords() -> some View {
        modifier(ProminentWords())
    }
}

private struct ProminentWords: ViewModifier {
    @Environment(\.colorScheme) private var colorScheme
    @Environment(\.colorSchemeContrast) private var contrast
    @Environment(\.isEnabled) private var isEnabled

    func body(content: Content) -> some View {
        // In every other state the button's style picks the color, such as a
        // disabled button's gray.
        if colorScheme == .dark, contrast == .increased, isEnabled {
            content.foregroundStyle(.black)
        } else {
            content
        }
    }
}
