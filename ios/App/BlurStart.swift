import SwiftUI

/// Starts the blur behind the wide button about where iOS's own welcome pages
/// start theirs.
///
/// iOS places the soft scroll edge effect by what is in the bar, and has no
/// setting for it. Over a glass button alone, rows are half blurred 14 pt above
/// the button. On iOS's own pages they are from 24 pt above it. Over text, the
/// effect ends 60 pt above the text's foot, so this word, which nobody sees or
/// hears, brings the half to 22 pt. Measured in iOS 27.2 simulators on Dec 25,
/// 2026 (design library, apple/ios-bottom-bar-widths).
///
/// Goes behind the button with `.background(alignment: .top)`. Ammy, Albums and
/// Nuzzle have the same file, so a change goes into all three.
struct BlurStart: View {
    /// From the button's top down to the word's foot.
    private static let depth: CGFloat = 20

    var body: some View {
        Text(verbatim: ".")
            .font(.system(size: 1))
            .foregroundStyle(.clear)
            .fixedSize()
            // In a bar with the soft effect, `accessibilityHidden` leaves the
            // word among the elements that accessibility features see. VoiceOver
            // didn't stop at it (iOS 27.2).
            .accessibilityRepresentation { EmptyView() }
            .alignmentGuide(.top) { $0[.bottom] - Self.depth }
    }
}
