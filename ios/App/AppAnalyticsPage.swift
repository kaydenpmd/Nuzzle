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
/// yet". The system exposes none of that page's measures. They were read that
/// day from iOS 27.2's own page, in simulators (design library,
/// apple/ios-setup-analytics).
///
/// At the accessibility text sizes the buttons are at the end of the text and
/// scroll with it, as on iOS's page. Over the text they would cover most of it.
///
/// Ammy, Albums and Nuzzle have the same file, so a change goes into all
/// three.
struct AppAnalyticsPage: View {
    /// Takes the answer, true for Share with Kayden.
    let answer: (Bool) -> Void

    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.horizontalSizeClass) private var horizontalSizeClass
    @Environment(\.dynamicTypeSize) private var typeSize
    /// The page's height between the safe areas.
    @State private var height: CGFloat = 0
    @State private var safeArea = EdgeInsets()
    @State private var isIconDrawn = false

    /// From an iPhone's sides to the text and the buttons, and from the foot of
    /// the screen to the lower button, where Ammy's own bar is too.
    private static let margin: CGFloat = 38

    var body: some View {
        page
            .modifier(UntitledPageTop(coversScreen: true))
            .onGeometryChange(for: CGFloat.self) { $0.size.height } action: { height = $0 }
            .onGeometryChange(for: EdgeInsets.self) { $0.safeAreaInsets } action: { safeArea = $0 }
            .task {
                LogFile.writeUnshared("[screen] App Analytics page shown")
                // The page takes half a second to slide in. iOS draws the icon
                // a third of a second after its page has stopped.
                try? await Task.sleep(for: .milliseconds(850))
                isIconDrawn = true
            }
    }

    @ViewBuilder
    private var page: some View {
        if typeSize.isAccessibilitySize {
            ScrollView {
                VStack(spacing: 0) {
                    text
                    // iOS's room between the text and the upper button. On a
                    // page that fits, the buttons are at the screen's foot.
                    Spacer(minLength: 44)
                    buttons
                }
                .frame(minHeight: height)
            }
            .scrollBounceBehavior(.basedOnSize)
        } else {
            ScrollView { text }
                .scrollBounceBehavior(.basedOnSize)
                .modifier(BottomBar(content: bar))
        }
    }

    private var text: some View {
        VStack(alignment: .leading, spacing: 1) {
            // iOS leaves 9% of the screen's height free under the status bar,
            // and 40 pt between the icon's place and the title.
            icon
                .frame(height: 80)
                .padding(.top, (height + safeArea.top + safeArea.bottom) * 0.09)
                .padding(.bottom, 39)
                .frame(maxWidth: .infinity)
            Text("App Analytics")
                .bold()
                .accessibilityAddTraits(.isHeader)
            Text(LogSharing.app.question)
                .foregroundStyle(.secondary)
        }
        .font(.title2)
        // In a regular-width window, as on an iPad, iOS gives the text wider
        // margins.
        .padding(.horizontal, horizontalSizeClass == .regular ? 88 : Self.margin)
    }

    @ViewBuilder
    private var icon: some View {
        // iOS's weight and scale, at the size that fills its 80 pt. The icon
        // doesn't follow the text size.
        let bars = Image(systemName: "chart.bar.xaxis")
            .font(.system(size: 58, weight: .light))
            .imageScale(.large)
            .foregroundStyle(.tint)
            .accessibilityHidden(true)
        if #available(iOS 26.0, *) {
            // The icon is hidden while the effect is active, and draws itself
            // when it ends.
            bars
                .symbolColorRenderingMode(.gradient)
                .symbolEffect(.drawOn, isActive: !isIconDrawn && !reduceMotion)
        } else {
            bars
        }
    }

    /// The two buttons, both with Semibold words, which stop growing one text
    /// size before the largest, as on iOS's page. At the accessibility text
    /// sizes iOS's buttons have 7 pt above and under their words, as SwiftUI's
    /// regular size has. The large size has 15.
    private var buttons: some View {
        ButtonStack {
            Button {
                LogFile.writeUnshared("[screen] Share with Kayden pressed on the App Analytics page")
                answer(true)
            } label: {
                label("Share with Kayden").prominentWords()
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
        .controlSize(typeSize.isAccessibilitySize ? .regular : .large)
        .dynamicTypeSize(...DynamicTypeSize.accessibility4)
        // iOS's wide Continue is this wide on an iPad.
        .frame(maxWidth: horizontalSizeClass == .regular ? 326 : nil)
        .padding(.horizontal, Self.margin)
        .padding(.bottom, max(0, Self.margin - safeArea.bottom))
    }

    /// The buttons over the text, with iOS's room and blur above them.
    private var bar: some View {
        buttons
            .background(alignment: .top) { BlurStart() }
            .padding(.top)
    }

    private func label(_ title: LocalizedStringKey) -> some View {
        // iOS's buttons are 52 pt high until their words need more.
        Text(title)
            .fontWeight(.semibold)
            .frame(maxWidth: .infinity, minHeight: typeSize.isAccessibilitySize ? 38 : nil)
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

/// The buttons one above the other, 10 pt apart. The container keeps the blue
/// button's light off the glass of the one below it, as on iOS's page.
private struct ButtonStack<Buttons: View>: View {
    @ViewBuilder let buttons: Buttons

    var body: some View {
        let stack = VStack(spacing: 10) { buttons }
        if #available(iOS 26.0, *) {
            GlassEffectContainer(spacing: 10) { stack }
        } else {
            stack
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
