# GTAG Database Checker

Un petit mod Gorilla Tag (BepInEx) qui vérifie les joueurs de ta room avec une liste publique de comptes signalés et affiche une notification quand il en trouve un.

- **Pas de menu.** Le mod tourne en arrière-plan. Pas de boutons, pas de pages, pas de touche à appuyer.
- **Cartes de notification** en haut à droite de l'écran (en haut à gauche si tu mets `Side = Left` ; VR et PC) : carte sombre arrondie, bordure colorée et halo doux qui pulsent, badge rond (`!` pour les alertes, `i` pour les infos système), une pastille (`FLAGGED`, `SYSTEM`), le pseudo, le label et une barre de temps. Les cartes glissent et s'effacent.
- **Halo en option** au-dessus des joueurs signalés : un anneau fin fixe, un anneau doux qui pulse vers l'extérieur et un petit losange au centre, de la couleur de la liste.
- **Liste mise à jour toute seule.** Elle télécharge `playerlist.json` au démarrage et le rafraîchit toutes les quelques minutes. Les nouveaux joueurs sont pris en compte sans redémarrer le jeu.

La liste vient de :
`https://raw.githubusercontent.com/Twil1ght-L4D2/GorillaTag-ModChecker-List/refs/heads/main/playerlist.json`

Page de la liste : [twil1ght-l4d2.github.io/GorillaTag-ModChecker-List](https://twil1ght-l4d2.github.io/GorillaTag-ModChecker-List/)

Tous les tricheurs de la liste sont trouvés par la communauté française de Gorilla Tag.

> Ce projet est fait avec de l'aide de l'IA.

---

## Téléchargement

- DLL : [GtDatabaseChecker.dll](https://github.com/Twil1ght-L4D2/GTDatabaseChecker/releases/download/v1.0.0/GtDatabaseChecker.dll)
- Releases : [github.com/Twil1ght-L4D2/GTDatabaseChecker/releases](https://github.com/Twil1ght-L4D2/GTDatabaseChecker/releases)
- Code source : [github.com/Twil1ght-L4D2/GTDatabaseChecker](https://github.com/Twil1ght-L4D2/GTDatabaseChecker)

Le projet est open source sous licence MIT. Voir [LICENSE](LICENSE).

---

## Installation

1. Installe [BepInEx](https://github.com/BepInEx/BepInEx) (la version utilisée par les mods Gorilla Tag).
2. Copie `GtDatabaseChecker.dll` dans :
   `Gorilla Tag/BepInEx/plugins/`
3. Lance le jeu. Au spawn, tu vois une petite carte : `Database ready · N flagged players`.

Le mod n'a pas besoin du fichier de liste sur le disque. Il télécharge toujours la dernière version.

---

## Ce qui se passe dans une room

- Quand tu rejoins une room, chaque joueur signalé déjà présent reçoit une carte :
  `DATABASE CHECKER` / `PlayerName` / `Cheater - Mod Menu` / `FLAGGED`.
- Quand un joueur signalé rejoint après toi, tu reçois la même notification.
- Un joueur signalé reçoit une seule notification par visite. S'il part et revient, tu la reçois de nouveau.
- Un anneau qui pulse flotte au-dessus de chaque joueur signalé (peut être désactivé).

Si le téléchargement échoue (hors ligne, GitHub en panne), le mod garde la dernière bonne liste téléchargée dans la session. Si aucune liste n'a été téléchargée, aucun joueur n'est signalé. Le mod ne signale jamais un joueur tout seul.

---

## Configuration

Au premier lancement, le mod crée `BepInEx/config/yorha.databasechecker.cfg`.

| Section | Clé | Défaut | Signification |
|---|---|---|---|
| Notifications | `Enabled` | `true` | Afficher les notifications pour les joueurs signalés. |
| Notifications | `DurationSeconds` | `8` | Durée d'affichage d'une notification, en secondes. |
| Notifications | `NotifyOnRoomJoin` | `true` | Alerte pour les joueurs signalés déjà dans la room quand tu arrives. |
| Notifications | `NotifyOnPlayerJoin` | `true` | Alerte quand un joueur signalé rejoint après toi. |
| Notifications | `Side` | `Right` | Coin de l'écran pour les cartes : `Right` ou `Left`. |
| Halo | `Enabled` | `true` | Afficher un anneau de couleur au-dessus des joueurs signalés. |
| Database | `Url` | *(URL de la liste publique)* | URL du fichier `playerlist.json`. |
| Database | `RefreshMinutes` | `5` | Fréquence de téléchargement de la liste, en minutes (minimum 1). |

Les changements de `Halo.Enabled` et `Notifications.Enabled` s'appliquent en direct. Les autres valeurs s'appliquent au prochain rafraîchissement ou au redémarrage.

---

## Format de la liste

`playerlist.json` est un objet JSON avec un tableau `specialPlayers` :

```json
{
  "version": "1.4.0",
  "description": "Public list of flagged Gorilla Tag accounts",
  "specialPlayers": [
    {
      "userId": "1F36F73CEB9D3418",
      "label": "Cheater - Mod Menu",
      "color": "#FF1744"
    }
  ]
}
```

- `userId` : l'ID Photon / PlayFab du joueur. C'est l'ID que Gorilla Tag montre dans les infos du joueur ; il ne change pas avec le pseudo.
- `label` : le texte affiché dans la notification.
- `color` : couleur hex (`#RRGGBB` ou `RRGGBB`) utilisée pour le halo. Blanc si absent ou invalide.

Le mod ignore les lignes avec un `userId` vide.

---

## Compiler depuis le code source

Prérequis : .NET SDK, Gorilla Tag avec BepInEx installé au chemin Steam par défaut.

```powershell
dotnet build GtDatabaseChecker.csproj -c Release
```

Le build copie `GtDatabaseChecker.dll` dans `BepInEx/plugins` tout seul. Les chemins vers les DLL de Gorilla Tag sont en haut de `GtDatabaseChecker.csproj` ; modifie-les si ton installation n'est pas dans `C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag`.

Les cartes de notification sont dans `NotificationUi.cs` avec Unity UI et TextMeshPro, sans bibliothèque UI externe. Les utilisateurs n'installent qu'un seul fichier.

---

## Notes

- Le mod lit seulement la liste publique. Il ne détecte pas les mods à partir des données du jeu, et il n'envoie rien sur toi ou les autres joueurs.
- La liste est tenue par ses auteurs. Un signalement est une affirmation de cette liste, pas une preuve.
- Ce projet est fait avec de l'aide de l'IA.

---

## Licence

MIT. Voir [LICENSE](LICENSE).
