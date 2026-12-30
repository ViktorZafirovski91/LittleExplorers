import 'dart:typed_data';

import 'package:crypto/crypto.dart';
import 'package:material_ui/material_ui.dart';

import '../api_client.dart';
import 'image_store.dart';

/// Loads question and category images by hash (ADR-0012 slice I4): cache first, then `GET /media/images/{hash}`.
/// The URL carries only the hash; nothing is logged; bytes whose SHA-256 differs from the release hash are discarded.
class ImageService {
  ImageService({required this.api, required this.store});
  final ApiClient api;
  final ImageStore store;
  final _inFlight = <String, Future<Uint8List?>>{};

  /// [signedIn] sends the bearer token (needed only for premium-only images); free images are fetched anonymously.
  /// Null on any failure.
  Future<Uint8List?> load(String hash, {bool signedIn = false}) =>
      _inFlight.putIfAbsent(hash, () => _load(hash, signedIn).whenComplete(() {
        _inFlight.remove(hash); // block body: returning the removed future would make it wait on itself
      }));

  /// Drops every cached image (called on sign-out). In-flight loads may still write one file afterwards; it is hash-verified.
  Future<void> clearCache() => store.clear();

  Future<Uint8List?> _load(String hash, bool signedIn) async {
    try {
      final cached = await store.read(hash);
      if (cached != null && _matches(cached, hash)) return cached;
      final response = await api.getRaw('/media/images/$hash', auth: signedIn);
      if (response.status != 200 || !_matches(response.bytes, hash)) return null;
      await store.write(hash, response.bytes);
      return response.bytes;
    } on Exception {
      return null; // offline or server trouble: the placeholder stays
    }
  }

  static bool _matches(Uint8List bytes, String hash) => sha256.convert(bytes).toString() == hash;
}

/// Gives widgets the [ImageService] without threading it through every route. Without a scope (isolated tests, rollback)
/// no image is requested and the placeholder shows.
class ImageServiceScope extends InheritedWidget {
  const ImageServiceScope({super.key, required this.service, required super.child});
  final ImageService service;

  static ImageService? of(BuildContext context) => context.getInheritedWidgetOfExactType<ImageServiceScope>()?.service;

  @override
  bool updateShouldNotify(ImageServiceScope old) => old.service != service;
}
