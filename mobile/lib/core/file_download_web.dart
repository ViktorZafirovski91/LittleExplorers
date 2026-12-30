import 'dart:js_interop';

const bool canDownload = true;

@JS('Blob')
extension type _Blob._(JSObject _) implements JSObject {
  external factory _Blob(JSArray<JSString> parts, _BlobOptions options);
}

extension type _BlobOptions._(JSObject _) implements JSObject {
  external factory _BlobOptions({String type});
}

@JS('URL')
extension type _Url._(JSObject _) implements JSObject {
  external static String createObjectURL(_Blob blob);
  external static void revokeObjectURL(String url);
}

extension type _Anchor._(JSObject _) implements JSObject {
  external set href(String value);
  external set download(String value);
  external void click();
}

@JS('document.createElement')
external _Anchor _createElement(String tag);

/// Blob + temporary anchor: the standard browser download without any package.
bool downloadText(String fileName, String content, String mimeType) {
  try {
    final blob = _Blob([content.toJS].toJS, _BlobOptions(type: mimeType));
    final url = _Url.createObjectURL(blob);
    final anchor = _createElement('a')
      ..href = url
      ..download = fileName;
    anchor.click();
    _Url.revokeObjectURL(url);
    return true;
  } on Object {
    return false;
  }
}
