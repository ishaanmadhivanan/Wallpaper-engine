import AppKit
import AVFoundation
import ScreenCaptureKit
import UniformTypeIdentifiers

// Only an audio output is attached. Samples are reduced to 32 short-lived levels.
final class Spectrum: NSObject, SCStreamOutput, SCStreamDelegate {
    private let queue = DispatchQueue(label: "Drift.audio")
    private var stream: SCStream?
    private var generation = 0
    private var last = 0.0
    var update: ([CGFloat]) -> Void = { _ in }
    var error: (String) -> Void = { _ in }

    func stop() {
        generation += 1
        stream?.stopCapture { _ in }
        stream = nil
        update([])
    }

    func start() {
        stop()
        let token = generation
        Task { @MainActor in
            do {
                let available = try await SCShareableContent.excludingDesktopWindows(true, onScreenWindowsOnly: true)
                guard token == generation else { return }
                guard let display = available.displays.first else { throw CocoaError(.fileReadUnknown) }
                let filter = SCContentFilter(display: display, excludingWindows: [])
                let config = SCStreamConfiguration()
                config.width = 16
                config.height = 16
                config.minimumFrameInterval = CMTime(value: 1, timescale: 1)
                config.capturesAudio = true
                config.excludesCurrentProcessAudio = true
                config.sampleRate = 48000
                config.channelCount = 2
                let capture = SCStream(filter: filter, configuration: config, delegate: self)
                try capture.addStreamOutput(self, type: .audio, sampleHandlerQueue: queue)
                stream = capture
                try await capture.startCapture()
                if generation != token { try? await capture.stopCapture() }
            } catch {
                if token == generation { stop(); self.error(error.localizedDescription) }
            }
        }
    }

    func stream(_ stream: SCStream, didStopWithError failure: Error) {
        DispatchQueue.main.async {
            guard self.stream === stream else { return }
            self.stop()
            self.error(failure.localizedDescription)
        }
    }

    func stream(_ stream: SCStream, didOutputSampleBuffer buffer: CMSampleBuffer, of type: SCStreamOutputType) {
        let now = CACurrentMediaTime()
        guard type == .audio, now - last >= 0.032,
              let format = CMSampleBufferGetFormatDescription(buffer),
              let desc = CMAudioFormatDescriptionGetStreamBasicDescription(format)?.pointee,
              desc.mFormatID == kAudioFormatLinearPCM, desc.mBitsPerChannel == 32,
              desc.mFormatFlags & kAudioFormatFlagIsFloat != 0,
              let block = CMSampleBufferGetDataBuffer(buffer) else { return }
        last = now
        let stride = max(1, Int(desc.mBytesPerFrame)/4)
        let n = min(1024, CMSampleBufferGetNumSamples(buffer))
        guard n >= 64, stride <= 8, CMBlockBufferGetDataLength(block) >= n*stride*4 else { return }
        var samples = [Float](repeating: 0, count: n*stride)
        let status = samples.withUnsafeMutableBytes { bytes in
            CMBlockBufferCopyDataBytes(block, atOffset: 0, dataLength: bytes.count, destination: bytes.baseAddress!)
        }
        guard status == noErr else { return }
        var levels = [CGFloat]()
        for band in 0..<32 {
            let f = 72.0 * pow(160.0, Double(band)/31)
            let k = 2 * cos(2 * Double.pi * f / desc.mSampleRate)
            var a = 0.0, b = 0.0
            for i in 0..<n {
                let next = Double(samples[i*stride]) + k*a - b
                b = a
                a = next
            }
            let amplitude = sqrt(max(0, a*a + b*b - k*a*b))/Double(n)
            levels.append(CGFloat(min(1, log1p(amplitude * 200)/3)))
        }
        DispatchQueue.main.async { if self.stream === stream { self.update(levels) } }
    }
}

final class Desktop {
    let window: NSWindow
    let player = AVQueuePlayer()
    var loop: AVPlayerLooper?
    let time = CATextLayer(), date = CATextLayer()
    var bars = [CALayer]()
    var observation: NSKeyValueObservation?
    var failure: ((String) -> Void)?
    let height: CGFloat

    init(screen: NSScreen, url: URL, fit: Bool, clock: Bool) {
        let frame = screen.frame
        let w = frame.width, h = frame.height
        height = min(h, w*1.15)
        window = NSWindow(contentRect: frame, styleMask: .borderless, backing: .buffered, defer: false)
        window.isReleasedWhenClosed = false
        window.setFrame(frame, display: false)
        window.backgroundColor = .black
        window.hasShadow = false
        window.ignoresMouseEvents = true
        window.level = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.desktopWindow)) + 1)
        window.collectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle]
        let root = CALayer()
        root.frame = CGRect(origin: .zero, size: frame.size)
        root.masksToBounds = true
        window.contentView?.wantsLayer = true
        window.contentView?.layer = root
        if ["jpg","jpeg","png","heic","webp","tiff","bmp"].contains(url.pathExtension.lowercased()),
           let image = NSImage(contentsOf: url) {
            root.contents = image.cgImage(forProposedRect: nil, context: nil, hints: nil)
            root.contentsGravity = fit ? .resizeAspect : .resizeAspectFill
        } else {
            player.isMuted = true
            player.preventsDisplaySleepDuringVideoPlayback = false
            let layer = AVPlayerLayer(player: player)
            layer.frame = root.bounds
            layer.videoGravity = fit ? .resizeAspect : .resizeAspectFill
            root.addSublayer(layer)
            loop = AVPlayerLooper(player: player, templateItem: AVPlayerItem(url: url))
            observation = loop?.observe(\.status, options: [.initial,.new]) { [weak self] item, _ in
                if item.status == .failed {
                    let reason = item.error?.localizedDescription ?? "Video could not be looped."
                    DispatchQueue.main.async { self?.failure?(reason) }
                }
            }
        }
        for label in [time,date] {
            let big = label === time
            let size = height * (big ? 0.098 : 0.022)
            label.font = NSFont.monospacedDigitSystemFont(ofSize: size, weight: big ? .light : .medium)
            label.fontSize = size
            label.alignmentMode = .center
            label.foregroundColor = NSColor.white.cgColor
            label.contentsScale = screen.backingScaleFactor
            label.shadowOpacity = 0.8
            label.shadowOffset = CGSize(width: 0, height: -1)
            label.shadowRadius = 4
            label.frame = CGRect(x: 0, y: h - height*(big ? 0.18 : 0.216), width: w, height: size*1.35)
            label.isHidden = !clock
            root.addSublayer(label)
        }
        for i in -31...31 {
            let bar = CALayer()
            bar.position = CGPoint(x: w/2 + CGFloat(i)*height*0.006, y: h-height*0.258)
            bar.backgroundColor = NSColor.white.withAlphaComponent(0.9).cgColor
            bar.cornerRadius = 1.4
            root.addSublayer(bar)
            bars.append(bar)
        }
        window.orderFrontRegardless()
    }

    func showLevels(_ values: [CGFloat]) {
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        for (i, bar) in bars.enumerated() {
            bar.isHidden = values.isEmpty
            if !values.isEmpty {
                bar.bounds = CGRect(x: 0, y: 0, width: height*0.0038, height: 3+height*0.052*values[abs(i-31)])
            }
        }
        CATransaction.commit()
    }

    func close() {
        observation = nil
        player.pause()
        loop?.disableLooping()
        player.removeAllItems()
        window.orderOut(nil)
        window.close()
    }
}
final class Drift: NSObject, NSApplicationDelegate {
    let defaults = UserDefaults.standard
    let audio = Spectrum()
    var desktops = [Desktop]()
    var status: NSStatusItem!
    var url: URL?
    var paused = false, listening = false
    var fit = false, clock = true, mainOnly = false
    var previousMinute = ""
    var timer: Timer?
    let hours = DateFormatter(), day = DateFormatter()

    func applicationDidFinishLaunching(_ note: Notification) {
        status = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        status.button?.title = "≋ Drift"
        hours.dateFormat = "HH:mm"
        day.dateFormat = "EEEE  ·  d MMMM"
        audio.update = { [weak self] levels in self?.desktops.forEach { $0.showLevels(levels) } }
        audio.error = { [weak self] message in
            self?.listening = false
            self?.menu()
            self?.alert("Audio unavailable", message)
        }
        NotificationCenter.default.addObserver(self, selector: #selector(render), name: NSApplication.didChangeScreenParametersNotification, object: nil)
        timer = Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { [weak self] _ in self?.tick() }
        fit = defaults.bool(forKey: "fit")
        clock = !defaults.bool(forKey: "hideClock")
        mainOnly = defaults.bool(forKey: "mainOnly")
        menu()
        if let file = defaults.string(forKey: "current"), FileManager.default.fileExists(atPath: file) {
            select(URL(fileURLWithPath: file))
        } else { choose() }
    }

    func alert(_ title: String, _ text: String) {
        NSApp.activate(ignoringOtherApps: true)
        let a = NSAlert()
        a.messageText = title
        a.informativeText = text
        a.runModal()
    }

    func tick() {
        let now = Date()
        let value = hours.string(from: now)
        if previousMinute == value { return }
        previousMinute = value
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        for surface in desktops {
            surface.time.string = value
            surface.date.string = day.string(from: now).uppercased()
        }
        CATransaction.commit()
    }

    func menu() {
        let m = NSMenu()
        func add(_ text: String, _ action: Selector, _ key: String = "", checked: Bool = false) {
            let item = NSMenuItem(title: text, action: action, keyEquivalent: key)
            item.target = self
            item.state = checked ? .on : .off
            m.addItem(item)
        }
        add("Open wallpaper…", #selector(choose), "o")
        for path in defaults.stringArray(forKey: "recent") ?? [] {
            let u = URL(fileURLWithPath: path)
            add(u.deletingPathExtension().lastPathComponent, #selector(recent(_:)), checked: url == u)
            m.items.last?.representedObject = u
        }
        m.addItem(.separator())
        add("Clock and date", #selector(toggleClock), checked: clock)
        add("React to Mac audio", #selector(toggleAudio), checked: listening)
        add("Main display only", #selector(displays), checked: mainOnly)
        add("Fit instead of fill", #selector(size), checked: fit)
        m.addItem(.separator())
        add(paused ? "Resume" : "Pause", #selector(pause))
        add("Restore desktop", #selector(clear))
        add("Quit Drift", #selector(quit), "q")
        status.menu = m
    }

    @objc func choose() {
        NSApp.activate(ignoringOtherApps: true)
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [.mpeg4Movie, .quickTimeMovie, .jpeg, .png, .heic, .tiff] + [UTType(filenameExtension: "m4v")].compactMap { $0 }
        panel.prompt = "Set wallpaper"
        panel.message = "Choose a video or photo. Use ≋ Drift in the menu bar to change it."
        if panel.runModal() == .OK, let value = panel.url { select(value) }
    }

    @objc func recent(_ item: NSMenuItem) {
        if let value = item.representedObject as? URL { select(value) }
    }

    func select(_ value: URL) {
        guard FileManager.default.isReadableFile(atPath: value.path) else {
            alert("File unavailable", "Choose Open wallpaper to locate it again.")
            return
        }
        let files = defaults.stringArray(forKey: "recent") ?? []
        defaults.set(Array(([value.path] + files.filter { $0 != value.path }).prefix(10)), forKey: "recent")
        defaults.set(value.path, forKey: "current")
        url = value
        paused = false
        render()
    }

    @objc func render() {
        desktops.forEach { $0.close() }
        desktops.removeAll()
        if let file = url {
            for screen in NSScreen.screens.prefix(mainOnly ? 1 : NSScreen.screens.count) {
                let surface = Desktop(screen: screen, url: file, fit: fit, clock: clock)
                surface.failure = { [weak self] message in
                    guard let self = self, self.url == file else { return }
                    self.clear()
                    self.alert("Video unavailable", message)
                }
                desktops.append(surface)
            }
        }
        previousMinute = ""
        tick()
        sync()
    }

    func sync() {
        for screen in desktops where screen.loop != nil {
            if paused { screen.player.pause() } else { screen.player.play() }
        }
        if listening && !paused && !desktops.isEmpty { audio.start() } else { audio.stop() }
        menu()
    }

    @objc func toggleClock() {
        clock.toggle()
        defaults.set(!clock, forKey: "hideClock")
        for s in desktops { s.time.isHidden = !clock; s.date.isHidden = !clock }
        menu()
    }
    @objc func toggleAudio() {
        if url == nil { choose() }
        guard url != nil else { return }
        listening.toggle()
        sync()
    }
    @objc func displays() { mainOnly.toggle(); defaults.set(mainOnly, forKey: "mainOnly"); render() }
    @objc func size() { fit.toggle(); defaults.set(fit, forKey: "fit"); render() }
    @objc func pause() { paused.toggle(); sync() }
    @objc func clear() {
        url = nil
        defaults.removeObject(forKey: "current")
        paused = false
        listening = false
        render()
    }
    @objc func quit() { NSApp.terminate(nil) }
    func applicationWillTerminate(_ notification: Notification) {
        audio.stop()
        desktops.forEach { $0.close() }
    }
}

if CommandLine.arguments.contains("--self-test") {
    print("Drift Apple Silicon build loaded")
} else {
    let app = NSApplication.shared
    let delegate = Drift()
    app.setActivationPolicy(.accessory)
    app.delegate = delegate
    withExtendedLifetime(delegate) { app.run() }
}

