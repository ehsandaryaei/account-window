# Privacy

AccountWindow has no telemetry, analytics, update server or account credential service. It does not send account data to its developer or GitHub. Starting the installed native app can trigger that app's normal network behavior.

The application reads each selected profile's local login file to show its saved identity and prevent a different account being substituted unnoticed. Credentials remain local and are passed to neither the UI nor diagnostic exports. No password is requested by AccountWindow.

Before a new native launch, login/config recovery copies may be written locally under `%LOCALAPPDATA%\AccountWindow\Backups`. These contain credentials and use a restricted Windows ACL. Keep them private. They are never included in the repository or release archive. No native credentials are copied during profile-reference import.

Redacted diagnostic exports contain app version, timestamp, profile/window counts, framework version and whether a native executable was found. They exclude emails, names, account IDs, local paths, login tokens, chat text and raw logs. Review exports before posting them.

To remove AccountWindow, close its controller and remove the portable installation. Removing the controller does not remove original or newly-created native profiles. Manage those local files deliberately and preserve required backups.
