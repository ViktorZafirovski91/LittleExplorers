import 'dart:convert';
import 'dart:io';
import 'dart:typed_data';

import 'package:crypto/crypto.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:little_explorers/core/api_client.dart';
import 'package:little_explorers/core/images/image_service.dart';
import 'package:little_explorers/core/images/image_store.dart';
import 'package:little_explorers/core/images/remote_image.dart';
import 'package:little_explorers/core/token_store.dart';
import 'package:little_explorers/features/learning/models.dart';

import '../support/content_fixtures.dart';

// A valid 1x1 PNG.
final _png = base64Decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==');
String _hash(List<int> b) => sha256.convert(b).toString();

ImageService _service(MockClient client, [ImageStore? store]) =>
    ImageService(api: ApiClient(baseUrl: 'http://t', tokens: MemoryTokenStore(), client: client), store: store ?? MemoryImageStore());

void main() {
  test('release parses image on question and category; absent or malformed means none', () {
    final h = _hash(_png);
    final q = Question.fromJson({...questionJson('q1'), 'image': {'id': 'i', 'hash': h, 'w': 800, 'h': 600, 'alt': 'A cat'}});
    expect(q.image!.hash, h);
    expect(q.image!.alt, 'A cat');
    expect(Question.fromJson(questionJson('q2')).image, isNull);
    expect(Question.fromJson({...questionJson('q3'), 'image': {'hash': 'nope'}}).image, isNull);
    expect(Category.fromJson({'id': 'c', 'name': 'N', 'image': {'id': 'i', 'hash': h, 'w': 1, 'h': 1, 'alt': ''}}).image, isNotNull);
    expect(Category.fromJson({'id': 'c', 'name': 'N'}).image, isNull);
  });

  test('loads by hash only, anonymous, caches, and rejects bytes with the wrong hash', () async {
    final h = _hash(_png);
    final seen = <http.Request>[];
    final client = MockClient((r) async {
      seen.add(r);
      return http.Response.bytes(r.url.path.endsWith(h) ? _png : Uint8List.fromList([1, 2, 3]), 200);
    });
    final service = _service(client);
    expect(await service.load(h), _png);
    expect(await service.load(h), _png); // second call served from the cache
    expect(seen, hasLength(1));
    expect(seen.single.url.toString(), 'http://t/api/v1/media/images/$h');
    expect(seen.single.url.hasQuery, isFalse);
    expect(seen.single.headers.containsKey('Authorization'), isFalse);
    expect(await service.load('a' * 64), isNull); // bytes do not match the hash
  });

  test('failure gives null instead of throwing', () async {
    final service = _service(MockClient((r) async => throw http.ClientException('offline')));
    expect(await service.load(_hash(_png)), isNull);
    expect(await _service(MockClient((r) async => http.Response('', 404))).load(_hash(_png)), isNull);
  });

  test('memory store evicts the least recently used entry over the cap', () async {
    final s = MemoryImageStore(maxBytes: 10);
    await s.write('a', Uint8List(6));
    await s.write('b', Uint8List(4));
    await s.read('a');
    await s.write('c', Uint8List(4));
    expect(await s.read('b'), isNull);
    expect(await s.read('a'), isNotNull);
    expect(await s.read('c'), isNotNull);
  });

  testWidgets('shows the placeholder with the alt label, then the image; without a scope nothing is requested', (tester) async {
    final h = _hash(_png);
    final image = ImageRef(id: 'i', hash: h, width: 4, height: 3, alt: 'A friendly cat');
    await tester.pumpWidget(MaterialApp(home: Scaffold(body: RemoteImage(image: image))));
    expect(find.byType(Image), findsNothing);
    expect(find.bySemanticsLabel('A friendly cat'), findsOneWidget);

    final service = _service(MockClient((r) async => http.Response.bytes(_png, 200)));
    await tester.pumpWidget(MaterialApp(home: Scaffold(body: ImageServiceScope(service: service, child: RemoteImage(image: image)))));
    expect(find.byType(Image), findsNothing); // still loading: placeholder only
    await tester.runAsync(() => Future<void>.delayed(const Duration(milliseconds: 50)));
    await tester.pump();
    expect(find.byType(Image), findsOneWidget);
  });

  test('clearCache empties the memory store so premium images do not outlive sign-out', () async {
    final h = _hash(_png);
    final store = MemoryImageStore();
    await store.write(h, _png);
    expect(await store.read(h), isNotNull);
    await _service(MockClient((r) async => http.Response('', 500)), store).clearCache();
    expect(await store.read(h), isNull);
  });

  test('FileImageStore.clear deletes every cached file and tolerates a missing folder', () async {
    final dir = await Directory.systemTemp.createTemp('image_store_test');
    addTearDown(() => dir.delete(recursive: true));
    final store = FileImageStore(Directory('${dir.path}/cache'));
    await store.clear(); // folder does not exist yet
    final h = _hash(_png);
    await store.write(h, _png);
    await store.write('other', Uint8List.fromList([1, 2, 3]));
    expect(await store.read(h), isNotNull);
    await store.clear();
    expect(await store.read(h), isNull);
    expect(await store.read('other'), isNull);
  });
}
