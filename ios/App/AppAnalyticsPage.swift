import SwiftUI

/// The page that asks whether the app may share App Analytics, the first time
/// the app opens. App Analytics is the app's log with its private values taken
/// out (LogSharing.swift). The page is over the whole screen, as the owner
/// asked on Dec 23, 2026: "for my ios apps i think i would want a whole screen
/// for it on first open too".
///
/// It copies the App Analytics page of the iPhone's own setup in iOS 27, which
/// also has a link to more information. The owner settled the text on Dec 26,
/// 2026, and left the link out: "i don't want the blue link with more info
/// yet". The system exposes none of that page's measures, so they come from a
/// video of it on an iPhone 18 Pro (design library, apple/ios-setup-analytics)
/// and from What's New in Calendar on four devices in iOS 27.0
/// (apple/ios-bottom-bar-widths).
///
/// Ammy, Albums and Nuzzle have the same file, so a change goes into all
/// three.
struct AppAnalyticsPage: View {
    /// Takes the answer, true for Share with Kayden.
    let answer: (Bool) -> Void

    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.horizontalSizeClass) private var horizontalSizeClass
    /// From the status bar's foot to the screen's.
    @State private var height: CGFloat = 0
    @State private var bottomSafeArea: CGFloat = 0
    @State private var isIconDrawn = false

    /// From the screen's sides to the text and the buttons, and from its foot
    /// to the lower button. It's where iOS puts the wide Continue of its
    /// Welcome and What's New pages, and where Ammy's own bar is.
    private static let margin: CGFloat = 38

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 1) {
                icon
                    // iOS starts such a page 9% of its height down, and the
                    // icon is 10 pt lower on the iPhone 18 Pro.
                    .padding(.top, height * 0.09 + 10)
                    .padding(.bottom, 43)
                    .frame(maxWidth: .infinity)
                Text("App Analytics")
                    .bold()
                    .accessibilityAddTraits(.isHeader)
                Text(LogSharing.app.question)
                    .foregroundStyle(.secondary)
            }
            .font(.title2)
            // In a regular-width window, as on an iPad, the text has the width
            // it has in Calendar's sheet there.
            .frame(maxWidth: horizontalSizeClass == .regular ? 448 : nil)
            .padding(.horizontal, Self.margin)
            .frame(maxWidth: .infinity)
        }
        .scrollBounceBehavior(.basedOnSize)
        .modifier(BottomBar(content: buttons))
        .onGeometryChange(for: CGFloat.self) { $0.size.height + $0.safeAreaInsets.bottom } action: { height = $0 }
        .onGeometryChange(for: CGFloat.self) { $0.safeAreaInsets.bottom } action: { bottomSafeArea = $0 }
        .task {
            LogFile.writeUnshared("[screen] App Analytics page shown")
            // The page takes half a second to slide in. iOS draws the icon a
            // third of a second after its page has stopped.
            try? await Task.sleep(for: .milliseconds(850))
            isIconDrawn = true
        }
    }

    @ViewBuilder
    private var icon: some View {
        // 80 x 66 pt at this size, which doesn't follow the text size.
        let bars = Image(systemName: "chart.bar.xaxis")
            .font(.system(size: 78))
            .foregroundStyle(.tint)
            .accessibilityHidden(true)
        if #available(iOS 26.0, *) {
            // The icon is hidden while the effect is active, and draws itself
            // when it ends.
            bars.symbolEffect(.drawOn, isActive: !isIconDrawn && !reduceMotion)
        } else {
            bars
        }
    }

    /// The two buttons, 10 pt apart, both with Semibold words.
    private var buttons: some View {
        VStack(spacing: 10) {
            Button {
                LogFile.writeUnshared("[screen] Share with Kayden pressed on the App Analytics page")
                answer(true)
            } label: {
                label("Share with Kayden")
            }
            .modifier(GlassStyle(isProminent: true))
            Button {
                LogFile.writeUnshared("[screen] Don’t Share pressed on the App Analytics page")
                answer(false)
            } label: {
                label("Don’t Share")
            }
            .modifier(GlassStyle(isProminent: false))
        }
        .controlSize(.large)
        .background(alignment: .top) { BlurStart() }
        // iOS's wide Continue is this wide on an iPad.
        .frame(maxWidth: horizontalSizeClass == .regular ? 326 : nil)
        .padding(.top)
        .padding(.horizontal, Self.margin)
        .padding(.bottom, max(0, Self.margin - bottomSafeArea))
    }

    private func label(_ title: LocalizedStringKey) -> some View {
        Text(title)
            .fontWeight(.semibold)
            .frame(maxWidth: .infinity)
    }
}

/// Puts the buttons at the page's foot, with iOS 26's soft blur over the text
/// that scrolls under them, or on the system's bar before iOS 26.
private struct BottomBar<Bar: View>: ViewModifier {
    let content: Bar

    func body(content page: Content) -> some View {
        if #available(iOS 26.0, *) {
            page
                .scrollEdgeEffectStyle(.soft, for: .bottom)
                .safeAreaBar(edge: .bottom) { content }
        } else {
            page.safeAreaInset(edge: .bottom) {
                content.background(.bar)
            }
        }
    }
}

/// The system's glass button, tinted when prominent, or before iOS 26 its
/// bordered one.
private struct GlassStyle: ViewModifier {
    let isProminent: Bool

    func body(content: Content) -> some View {
        if #available(iOS 26.0, *) {
            if isProminent {
                content.buttonStyle(.glassProminent)
            } else {
                content.buttonStyle(.glass)
            }
        } else {
            if isProminent {
                content.buttonStyle(.borderedProminent)
            } else {
                content.buttonStyle(.bordered)
            }
        }
    }
}

extension View {
    /// Shows the App Analytics page over the whole screen until the person has
    /// answered it. The listing's pictures and the tests answer it with
    /// `-ShareLog NO`.
    func appAnalyticsPage() -> some View {
        modifier(AppAnalyticsPageShown())
    }
}

private struct AppAnalyticsPageShown: ViewModifier {
    @State private var isShown = LogSharing.answer == nil

    func body(content: Content) -> some View {
        content.fullScreenCover(isPresented: $isShown) {
            AppAnalyticsPage { share in
                LogSharing.setAnswer(share)
                isShown = false
            }
        }
    }
}
