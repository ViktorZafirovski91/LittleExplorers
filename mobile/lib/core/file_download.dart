import 'file_download_stub.dart' if (dart.library.js_interop) 'file_download_web.dart' as platform;

/// Whether this platform can save a text file straight from the app (browser download on web).
bool get canDownloadFiles => platform.canDownload;

/// Offers [content] to the user as a file called [fileName]. Returns false when the platform cannot.
bool downloadTextFile(String fileName, String content, {String mimeType = 'application/json'}) =>
    platform.downloadText(fileName, content, mimeType);
