import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import 'activity_controller.dart';
import 'learning_screens.dart';
import 'library.dart';
import 'question_screen.dart';

/// The child's favourites, newest first (F04-R6). Favourites are kept on the server per profile by question id, so they survive
/// restarts, reinstalls and language changes. Needs a connection; the heart is undone if saving fails.
class FavoritesScreen extends StatefulWidget {
  const FavoritesScreen({super.key, required this.library, required this.activity, required this.ageBand});
  final ContentLibrary library;
  final ActivityController activity;
  final String ageBand;

  @override
  State<FavoritesScreen> createState() => _FavoritesScreenState();
}

class _FavoritesScreenState extends State<FavoritesScreen> {
  @override
  void initState() {
    super.initState();
    widget.activity.loadFavorites();
  }

  Future<void> _remove(LibraryQuestion q) async {
    final t = AppLocalizations.of(context)!;
    final messenger = ScaffoldMessenger.of(context);
    final outcome = await widget.activity.toggleFavorite(q.question.id, q.language);
    if (outcome != FavoriteOutcome.done) messenger.showSnackBar(SnackBar(content: Text(t.saveFailed)));
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      appBar: AppBar(title: Text(t.favoritesTitle)),
      body: ListenableBuilder(
        listenable: widget.activity,
        builder: (context, _) {
          final activity = widget.activity;
          if (activity.favoritesState == LoadState.failed) {
            return Center(
              child: Padding(
                padding: const EdgeInsets.all(24),
                child: Column(mainAxisSize: MainAxisSize.min, children: [
                  Text(t.favoritesLoadFailed, textAlign: TextAlign.center, key: const Key('favorites-problem')),
                  const SizedBox(height: 16),
                  FilledButton(key: const Key('favorites-retry'), onPressed: activity.loadFavorites, child: Text(t.tryAgain)),
                ]),
              ),
            );
          }
          if (activity.favoritesState != LoadState.ready) return const Center(child: CircularProgressIndicator());
          // Ids that are not in the loaded release (e.g. archived questions) are skipped, not deleted.
          final items = [for (final id in activity.favoriteIds) ?widget.library.byId(id)];
          if (items.isEmpty) {
            return Center(
              child: Padding(
                padding: const EdgeInsets.all(24),
                child: Text(t.noFavorites, textAlign: TextAlign.center, key: const Key('no-favorites')),
              ),
            );
          }
          return ListView(children: [
            for (final q in items)
              QuestionTile(
                item: q,
                onOpen: () => openQuestion(context, widget.library, q, widget.ageBand, activity),
                action: IconButton(
                  key: Key('unfavorite-${q.question.id}'),
                  tooltip: t.removeFavorite,
                  icon: const Icon(Icons.favorite),
                  onPressed: () => _remove(q),
                ),
              ),
          ]);
        },
      ),
    );
  }
}
