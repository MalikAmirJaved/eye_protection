import GLib from 'gi://GLib';
import GObject from 'gi://GObject';
import St from 'gi://St';

import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';
import * as Main from 'resource:///org/gnome/shell/ui/main.js';
import * as PanelMenu from 'resource:///org/gnome/shell/ui/panelMenu.js';
import * as PopupMenu from 'resource:///org/gnome/shell/ui/popupMenu.js';

/* Generated from shared/product.json — do not edit by hand. */
const PRODUCT = {
  "displayName": "Eye Protection",
  "packageName": "eye-protection",
  "executableName": "eye_protection",
  "installLibDir": "/usr/lib/eye-protection",
  "iconName": "eye-protection",
  "extensionUuid": "eye-protection@eye-protection.local",
  "appIndicatorUuid": "ubuntu-appindicators@ubuntu.com",
  "breakColors": [
    {
      "name": "Black",
      "hex": "#000000"
    },
    {
      "name": "Midnight",
      "hex": "#0B1220"
    },
    {
      "name": "Forest",
      "hex": "#0C1B14"
    },
    {
      "name": "Plum",
      "hex": "#1B1026"
    },
    {
      "name": "Amber",
      "hex": "#211609"
    },
    {
      "name": "Light",
      "hex": "#F2F4F7"
    }
  ],
  "themes": [
    {
      "id": "system",
      "label": "System"
    },
    {
      "id": "dark",
      "label": "Dark"
    },
    {
      "id": "light",
      "label": "Light"
    }
  ],
  "commands": {
    "show": "show",
    "togglePause": "toggle-pause",
    "lockNow": "lock-now",
    "bodyBreakNow": "body-break-now",
    "waterBreakNow": "water-break-now",
    "quit": "quit",
    "setThemePrefix": "set-theme:",
    "setBackgroundPrefix": "set-background:",
    "setStartupPrefix": "set-startup:"
  }
};

function resolveApp() {
    return GLib.find_program_in_path(PRODUCT.executableName) ||
        `/usr/bin/${PRODUCT.executableName}` ||
        `${PRODUCT.installLibDir}/${PRODUCT.executableName}`;
}

function runCommand(command) {
    const app = resolveApp();
    try {
        GLib.spawn_async(
            null,
            [app, `--command=${command}`],
            null,
            GLib.SpawnFlags.SEARCH_PATH | GLib.SpawnFlags.STDOUT_TO_DEV_NULL | GLib.SpawnFlags.STDERR_TO_DEV_NULL,
            null);
    } catch (error) {
        console.error(`${PRODUCT.displayName}: could not run ${app}: ${error}`);
    }
}

const EyeProtectionIndicator = GObject.registerClass(
class EyeProtectionIndicator extends PanelMenu.Button {
    _init() {
        super._init(0.0, PRODUCT.displayName);

        this.add_child(new St.Icon({
            icon_name: `${PRODUCT.iconName}-symbolic`,
            style_class: 'system-status-icon',
            fallback_icon_name: PRODUCT.iconName,
        }));

        const commands = PRODUCT.commands;

        this.menu.addAction('Open settings', () => runCommand(commands.show));
        this.menu.addAction('Pause / Resume', () => runCommand(commands.togglePause));
        this.menu.addAction('Test eye break now', () => runCommand(commands.lockNow));
        this.menu.addAction('Test body break now', () => runCommand(commands.bodyBreakNow));
        this.menu.addAction('Test water break now', () => runCommand(commands.waterBreakNow));
        this.menu.addMenuItem(new PopupMenu.PopupSeparatorMenuItem());

        const themeMenu = new PopupMenu.PopupSubMenuMenuItem('Appearance');
        for (const theme of PRODUCT.themes) {
            themeMenu.menu.addAction(theme.label, () =>
                runCommand(`${commands.setThemePrefix}${theme.id}`));
        }
        this.menu.addMenuItem(themeMenu);

        const colorMenu = new PopupMenu.PopupSubMenuMenuItem('Break color');
        for (const color of PRODUCT.breakColors) {
            colorMenu.menu.addAction(color.name, () =>
                runCommand(`${commands.setBackgroundPrefix}${color.hex}`));
        }
        this.menu.addMenuItem(colorMenu);

        this.menu.addMenuItem(new PopupMenu.PopupSeparatorMenuItem());
        this.menu.addAction('Start when you sign in', () =>
            runCommand(`${commands.setStartupPrefix}1`));
        this.menu.addAction('Do not start at sign-in', () =>
            runCommand(`${commands.setStartupPrefix}0`));
        this.menu.addMenuItem(new PopupMenu.PopupSeparatorMenuItem());
        this.menu.addAction(`Quit ${PRODUCT.displayName}`, () => runCommand(commands.quit));
    }
});

export default class EyeProtectionExtension extends Extension {
    enable() {
        this._indicator = new EyeProtectionIndicator();
        Main.panel.addToStatusArea(this.uuid, this._indicator);
    }

    disable() {
        this._indicator?.destroy();
        this._indicator = null;
    }
}
