const express = require('express');
const cors = require('cors');
const path = require('path');
const sqlite3 = require('sqlite3');
const { open } = require('sqlite');

const app = express();
const PORT = 3000;

app.use(cors());
app.use(express.json());
app.use(express.static(path.join(__dirname, 'public')));

let db;

// Initialize Database
async function initDb() {
    db = await open({
        filename: path.join(__dirname, 'database.db'),
        driver: sqlite3.Database
    });

    // Create Tables
    await db.exec(`
        CREATE TABLE IF NOT EXISTS config (
            id INTEGER PRIMARY KEY CHECK (id = 1),
            maintenance INTEGER DEFAULT 0,
            banner_message TEXT DEFAULT 'Bienvenue sur RXCORP !',
            allow_mod_install INTEGER DEFAULT 1,
            allow_vr_mode INTEGER DEFAULT 1
        );

        CREATE TABLE IF NOT EXISTS users (
            steam_id TEXT PRIMARY KEY,
            username TEXT,
            is_premium INTEGER DEFAULT 0,
            is_banned INTEGER DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS servers (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            ip TEXT,
            port INTEGER,
            name TEXT,
            track TEXT,
            players INTEGER DEFAULT 0,
            max_players INTEGER DEFAULT 24,
            status TEXT DEFAULT 'En ligne'
        );
    `);

    // Seed default config if empty
    const configExists = await db.get('SELECT * FROM config WHERE id = 1');
    if (!configExists) {
        await db.run('INSERT INTO config (id, maintenance, banner_message, allow_mod_install, allow_vr_mode) VALUES (1, 0, "Bienvenue sur RXCORP !", 1, 1)');
    }

    // Seed some mock servers if empty
    const serversCount = await db.get('SELECT COUNT(*) as count FROM servers');
    if (serversCount.count === 0) {
        await db.run('INSERT INTO servers (ip, port, name, track, players, max_players) VALUES ("127.0.0.1", 9700, "RXCORP [FR] - Recrutement Championnat Saison 2", "Imola GP", 12, 24)');
        await db.run('INSERT INTO servers (ip, port, name, track, players, max_players) VALUES ("192.168.1.50", 9710, "RXCORP [TRACKDAY] - Nürburgring Nordschleife - Chill", "Nürburgring Nordschleife", 6, 32)');
        await db.run('INSERT INTO servers (ip, port, name, track, players, max_players) VALUES ("8.8.8.8", 9720, "RXCORP [GT3] - Spa-Francorchamps - 20min Race", "Spa-Francorchamps", 22, 24)');
    }
}

// ==========================================
// CLIENT API (For the Launcher Client)
// ==========================================

// Get configuration and check user rights
app.get('/api/client/config', async (req, res) => {
    try {
        const steamId = req.query.steam_id || '';
        const config = await db.get('SELECT * FROM config WHERE id = 1');
        
        let userStatus = {
            steam_id: steamId,
            is_premium: false,
            is_banned: false
        };

        if (steamId) {
            const user = await db.get('SELECT * FROM users WHERE steam_id = ?', [steamId]);
            if (user) {
                userStatus.is_premium = user.is_premium === 1;
                userStatus.is_banned = user.is_banned === 1;
            } else {
                await db.run('INSERT INTO users (steam_id, username, is_premium, is_banned) VALUES (?, ?, 0, 0)', [steamId, `Joueur_${steamId.substring(0, 5)}`]);
            }
        }

        res.json({
            status: userStatus.is_banned ? "banned" : "active",
            maintenance: {
                is_enabled: config.maintenance === 1,
                message: "Maintenance en cours. Veuillez patienter."
            },
            announcements: {
                show_banner: config.banner_message.length > 0,
                message: config.banner_message,
                type: "info"
            },
            features: {
                allow_mod_install: config.allow_mod_install === 1,
                allow_vr_mode: config.allow_vr_mode === 1,
                is_premium_unlocked: userStatus.is_premium
            }
        });
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

// Get public server list for the launcher
app.get('/api/client/servers', async (req, res) => {
    try {
        const servers = await db.all('SELECT * FROM servers');
        res.json(servers);
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

// ==========================================
// ADMIN API (For the Admin Panel Website)
// ==========================================

// Get all config settings
app.get('/api/admin/config', async (req, res) => {
    try {
        const config = await db.get('SELECT * FROM config WHERE id = 1');
        res.json(config);
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

// Update config settings
app.post('/api/admin/config', async (req, res) => {
    try {
        const { maintenance, banner_message, allow_mod_install, allow_vr_mode } = req.body;
        await db.run(`
            UPDATE config 
            SET maintenance = ?, banner_message = ?, allow_mod_install = ?, allow_vr_mode = ?
            WHERE id = 1
        `, [
            maintenance ? 1 : 0,
            banner_message || '',
            allow_mod_install ? 1 : 0,
            allow_vr_mode ? 1 : 0
        ]);
        res.json({ success: true, message: 'Configuration mise à jour !' });
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

// Get list of all users and licenses
app.get('/api/admin/users', async (req, res) => {
    try {
        const users = await db.all('SELECT * FROM users');
        res.json(users);
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

// Add or edit a user license
app.post('/api/admin/users', async (req, res) => {
    try {
        const { steam_id, username, is_premium, is_banned } = req.body;
        await db.run(`
            INSERT INTO users (steam_id, username, is_premium, is_banned)
            VALUES (?, ?, ?, ?)
            ON CONFLICT(steam_id) DO UPDATE SET
                username = excluded.username,
                is_premium = excluded.is_premium,
                is_banned = excluded.is_banned
        `, [
            steam_id,
            username || 'Anonyme',
            is_premium ? 1 : 0,
            is_banned ? 1 : 0
        ]);
        res.json({ success: true, message: 'Utilisateur mis à jour !' });
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

// Add a game server
app.post('/api/admin/servers', async (req, res) => {
    try {
        const { ip, port, name, track, players, max_players } = req.body;
        await db.run(`
            INSERT INTO servers (ip, port, name, track, players, max_players)
            VALUES (?, ?, ?, ?, ?, ?)
        `, [ip, port, name, track, players || 0, max_players || 24]);
        res.json({ success: true, message: 'Serveur ajouté !' });
    } catch (err) {
        res.status(500).json({ error: err.message });
    }
});

// Start Server
initDb().then(() => {
    app.listen(PORT, () => {
        console.log(`Backend RXCORP actif sur http://localhost:${PORT}`);
        console.log(`Panneau d'administration : http://localhost:${PORT}/admin.html`);
    });
});
