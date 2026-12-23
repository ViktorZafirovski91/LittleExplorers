import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../features/learning/models.dart';
import '../theme/design_tokens.dart';
import 'image_service.dart';

/// An illustration with a flat-colour placeholder while loading or when it fails; text around it never waits (ADR-0012).
/// Pass [signedIn] true only for an unlocked premium question.
class RemoteImage extends StatefulWidget {
  const RemoteImage({super.key, required this.image, this.signedIn = false, this.color = Tokens.creamDeep, this.borderRadius = Tokens.radiusKid});
  final ImageRef image;
  final bool signedIn;
  final Color color;
  final double borderRadius;

  @override
  State<RemoteImage> createState() => _RemoteImageState();
}

class _RemoteImageState extends State<RemoteImage> {
  Future<Uint8List?>? _bytes;
  ImageService? _service;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final service = ImageServiceScope.of(context);
    if (service != _service) {
      _service = service;
      _bytes = service?.load(widget.image.hash, signedIn: widget.signedIn);
    }
  }

  @override
  void didUpdateWidget(RemoteImage old) {
    super.didUpdateWidget(old);
    if (old.image.hash != widget.image.hash || old.signedIn != widget.signedIn) {
      _bytes = _service?.load(widget.image.hash, signedIn: widget.signedIn);
    }
  }

  @override
  Widget build(BuildContext context) {
    final placeholder = ColoredBox(color: widget.color);
    final alt = widget.image.alt;
    return Semantics(
      image: true,
      label: alt.isEmpty ? null : alt,
      excludeSemantics: true,
      child: ClipRRect(
        borderRadius: BorderRadius.circular(widget.borderRadius),
        child: AspectRatio(
          aspectRatio: 4 / 3,
          child: FutureBuilder<Uint8List?>(
            future: _bytes,
            builder: (context, snapshot) {
              final bytes = snapshot.data;
              if (bytes == null) return placeholder;
              return Image.memory(bytes, fit: BoxFit.cover, gaplessPlayback: true, errorBuilder: (_, _, _) => placeholder);
            },
          ),
        ),
      ),
    );
  }
}
