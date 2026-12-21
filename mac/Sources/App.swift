// Desktop window, menu bar item and start-up.
import AppKit
import ServiceManagement
import SwiftUI
import UserNotifications

/// Sits on the desktop, under normal windows, but can still take typing for the team search.
final class WidgetWindow: NSWindow {
    override var canBecomeKey: Bool { true }
}

@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate, UNUserNotificationCenterDelegate {
    let arguments = Array(CommandLine.arguments.dropFirst())
    var snapshotPath: String? { arguments.first == "--snapshot" && arguments.count >= 2 ? arguments[1] : nil }

    private var store: Store!
    private var window: WidgetWindow!
    private var statusItem: NSStatusItem?
    private var timer: Timer?
    private var pinned = false

    func applicationDidFinishLaunching(_ notification: Notification) {
        let snapshot = snapshotPath != nil
        store = Store(snapshot: snapshot)
        pinned = !snapshot && UserDefaults.standard.bool(forKey: "pinned")
        makeWindow()

        if let path = snapshotPath {
            takeSnapshot(to: path)
            return
        }

        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        statusItem?.button?.title = "⚽"
        let menu = NSMenu()
        menu.delegate = self
        statusItem?.menu = menu

        UNUserNotificationCenter.current().delegate = self
        if !store.following.isEmpty { store.requestPermission() }
        store.refresh(full: true)
        timer = Timer.scheduledTimer(withTimeInterval: 60, repeats: true) { [weak self] _ in
            Task { @MainActor in self?.store.tick() }
        }
        offerStartAtLogin()
    }

    private func makeWindow() {
        window = WidgetWindow(contentRect: NSRect(x: 0, y: 0, width: 340, height: 560),
                              styleMask: [.titled, .resizable, .fullSizeContentView], backing: .buffered, defer: false)
        window.title = "Football Fixtures"
        window.titleVisibility = .hidden
        window.titlebarAppearsTransparent = true
        for button in [NSWindow.ButtonType.closeButton, .miniaturizeButton, .zoomButton] {
            window.standardWindowButton(button)?.isHidden = true
        }
        window.appearance = NSAppearance(named: .darkAqua)
        window.backgroundColor = NSColor(red: 0.08, green: 0.10, blue: 0.13, alpha: 1)
        window.isMovableByWindowBackground = true
        window.isReleasedWhenClosed = false
        window.collectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle]

        let content = NSHostingView(rootView: WidgetView(store: store))
        content.sizingOptions = [] // the user decides the size, not the content
        window.contentView = content
        window.minSize = NSSize(width: 260, height: 240)

        // Top right on first run; afterwards macOS restores the last size and position.
        if let screen = NSScreen.main?.visibleFrame {
            window.setFrame(NSRect(x: screen.maxX - 356, y: screen.maxY - 576, width: 340, height: 560), display: false)
        }
        if snapshotPath == nil { window.setFrameAutosaveName("FootballWidget") }
        applyLevel()
        window.orderFrontRegardless()
    }

    private func applyLevel() {
        let desktop = Int(CGWindowLevelForKey(.desktopIconWindow)) + 1
        window.level = pinned ? .floating : NSWindow.Level(rawValue: desktop)
    }

    // MARK: menu bar

    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()
        func add(_ title: String, _ action: Selector, checked: Bool = false, to target: NSMenu) -> NSMenuItem {
            let item = NSMenuItem(title: title, action: action, keyEquivalent: "")
            item.target = self
            item.state = checked ? .on : .off
            target.addItem(item)
            return item
        }
        _ = add("Show widget", #selector(showWidget), to: menu)
        _ = add("Followed teams...", #selector(showTeams), to: menu)
        _ = add("Always on top", #selector(togglePinned), checked: pinned, to: menu)

        let competitions = NSMenu()
        for c in Competition.all {
            add(c.name, #selector(toggleCompetition(_:)), checked: store.enabled.contains(c.id), to: competitions).representedObject = c.id
        }
        let parent = NSMenuItem(title: "Competitions", action: nil, keyEquivalent: "")
        parent.submenu = competitions
        menu.addItem(parent)

        menu.addItem(.separator())
        _ = add("Start at login", #selector(toggleLogin), checked: SMAppService.mainApp.status == .enabled, to: menu)
        _ = add("Send test notification", #selector(testNotification), to: menu)
        _ = add("Refresh", #selector(refresh), to: menu)
        menu.addItem(.separator())
        _ = add("Quit Football Widget", #selector(quit), to: menu)
    }

    /// Brings the widget above other windows until another app is used.
    @objc private func showWidget() {
        window.level = .floating
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
    }

    func applicationDidResignActive(_ notification: Notification) { applyLevel() }

    @objc private func showTeams() {
        showWidget()
        store.picking = true
    }

    @objc private func togglePinned() {
        pinned.toggle()
        UserDefaults.standard.set(pinned, forKey: "pinned")
        applyLevel()
    }

    @objc private func toggleCompetition(_ item: NSMenuItem) {
        guard let id = item.representedObject as? String else { return }
        store.setEnabled(id, !store.enabled.contains(id))
    }

    @objc private func toggleLogin() {
        do {
            if SMAppService.mainApp.status == .enabled { try SMAppService.mainApp.unregister() }
            else { try SMAppService.mainApp.register() }
        } catch {
            NSAlert(error: error).runModal()
        }
    }

    @objc private func testNotification() { store.sendTestNotification() }
    @objc private func refresh() { store.refresh(full: true) }
    @objc private func quit() { NSApp.terminate(nil) }

    private func offerStartAtLogin() {
        // Only once, and only from a permanent location (not from the disk image).
        if UserDefaults.standard.bool(forKey: "askedLogin") || !Bundle.main.bundlePath.contains("/Applications/") { return }
        UserDefaults.standard.set(true, forKey: "askedLogin")
        NSApp.activate(ignoringOtherApps: true)
        let alert = NSAlert()
        alert.messageText = "Start Football Widget when you log in?"
        alert.informativeText = "You can change this later from the ⚽ menu."
        alert.addButton(withTitle: "Yes")
        alert.addButton(withTitle: "No")
        if alert.runModal() == .alertFirstButtonReturn { toggleLogin() }
    }

    // Show banners even while the widget is the active app.
    nonisolated func userNotificationCenter(_ center: UNUserNotificationCenter, willPresent notification: UNNotification,
                                            withCompletionHandler done: @escaping (UNNotificationPresentationOptions) -> Void) {
        done([.banner, .sound])
    }

    // MARK: self-check

    /// --snapshot file.png [width height [teams]]: renders the widget to an image and exits.
    private func takeSnapshot(to path: String) {
        if arguments.count >= 4, let w = Double(arguments[2]), let h = Double(arguments[3]) {
            window.setFrame(NSRect(x: 40, y: 40, width: w, height: h), display: true)
        }
        if arguments.count >= 5 && arguments[4] == "teams" { store.picking = true } else { store.refresh(full: true) }

        Task { @MainActor in
            for _ in 0..<60 {
                try? await Task.sleep(nanoseconds: 1_000_000_000)
                if !store.loading { break }
            }
            try? await Task.sleep(nanoseconds: 8_000_000_000) // let crests download
            if let view = window.contentView, let bitmap = view.bitmapImageRepForCachingDisplay(in: view.bounds) {
                view.cacheDisplay(in: view.bounds, to: bitmap)
                try? bitmap.representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: path))
            }
            print("snapshot \(path): matches=\(store.visible.count) failures=\(store.failures) window=\(window.frame.size)")
            NSApp.terminate(nil)
        }
    }
}

@main
struct Main {
    @MainActor static func main() {
        let app = NSApplication.shared
        let delegate = AppDelegate()
        app.delegate = delegate
        app.setActivationPolicy(.accessory) // menu bar only, no Dock icon
        app.run()
    }
}
