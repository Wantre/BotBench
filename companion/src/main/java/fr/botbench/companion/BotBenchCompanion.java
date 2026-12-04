package fr.botbench.companion;

import net.fabricmc.api.ClientModInitializer;
import net.minecraft.client.KeyMapping;
import net.minecraft.client.Minecraft;
import net.minecraft.client.Screenshot;
import net.minecraft.client.multiplayer.ServerData;
import net.minecraft.client.player.LocalPlayer;

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.io.OutputStreamWriter;
import java.io.Writer;
import java.net.InetAddress;
import java.net.ServerSocket;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.util.Locale;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.Executors;
import java.util.concurrent.ScheduledExecutorService;
import java.util.concurrent.TimeUnit;

/**
 * Mod compagnon BotBench : écoute sur 127.0.0.1:{botbench.port} (uniquement en local).
 * Une ligne de commande -> une ligne de réponse. Inactif si la propriété n'est pas fournie.
 *
 * ping | status | chat <texte> | cmd <commande sans /> | key <forward|back|left|right|jump|sneak|sprint|attack|use> <ms>
 * look <yaw> <pitch> | screenshot | closescreen | disconnect | quit
 */
public final class BotBenchCompanion implements ClientModInitializer {
    private static final ScheduledExecutorService TIMER = Executors.newSingleThreadScheduledExecutor(r -> {
        Thread t = new Thread(r, "BotBench-timer"); t.setDaemon(true); return t;
    });

    @Override
    public void onInitializeClient() {
        int port = Integer.getInteger("botbench.port", 0);
        if (port <= 0) return;
        Thread t = new Thread(() -> serve(port), "BotBench-companion");
        t.setDaemon(true);
        t.start();
    }

    private static void serve(int port) {
        try (ServerSocket ss = new ServerSocket(port, 16, InetAddress.getLoopbackAddress())) {
            System.out.println("[BotBench] compagnon à l'écoute sur 127.0.0.1:" + port);
            while (true) {
                Socket s = ss.accept();
                Thread h = new Thread(() -> handle(s), "BotBench-conn");
                h.setDaemon(true);
                h.start();
            }
        } catch (Exception e) {
            System.out.println("[BotBench] compagnon arrêté : " + e);
        }
    }

    private static void handle(Socket s) {
        try (s; BufferedReader in = new BufferedReader(new InputStreamReader(s.getInputStream(), StandardCharsets.UTF_8));
             Writer out = new OutputStreamWriter(s.getOutputStream(), StandardCharsets.UTF_8)) {
            s.setSoTimeout(30000);
            String line;
            while ((line = in.readLine()) != null) {
                String resp;
                line = line.replace("\uFEFF", "").trim(); // BOM éventuel envoyé par certains clients
                if (line.isEmpty()) continue;
                try { resp = run(line).get(10, TimeUnit.SECONDS); }
                catch (Exception e) { resp = "ERR " + e.getClass().getSimpleName() + ": " + e.getMessage(); }
                out.write(resp.replace('\n', ' ') + "\n");
                out.flush();
            }
        } catch (Exception ignored) { }
    }

    /** Exécute la commande sur le thread du jeu. */
    private static CompletableFuture<String> run(String line) {
        CompletableFuture<String> f = new CompletableFuture<>();
        Minecraft mc = Minecraft.getInstance();
        if (line.equals("ping")) { f.complete("OK pong"); return f; }
        mc.execute(() -> {
            try { f.complete(exec(mc, line)); }
            catch (Throwable e) { f.complete("ERR " + e); }
        });
        return f;
    }

    private static String exec(Minecraft mc, String line) {
        int sp = line.indexOf(' ');
        String cmd = (sp < 0 ? line : line.substring(0, sp)).toLowerCase(Locale.ROOT);
        String arg = sp < 0 ? "" : line.substring(sp + 1).trim();
        LocalPlayer p = mc.player;
        switch (cmd) {
            case "status": return "OK " + status(mc);
            case "chat":
                if (p == null) return "ERR pas en jeu";
                if (arg.startsWith("/")) p.connection.sendCommand(arg.substring(1));
                else p.connection.sendChat(arg);
                return "OK envoyé";
            case "cmd":
                if (p == null) return "ERR pas en jeu";
                p.connection.sendCommand(arg.startsWith("/") ? arg.substring(1) : arg);
                return "OK commande envoyée";
            case "key": {
                String[] a = arg.split("\\s+");
                KeyMapping k = key(mc, a[0]);
                if (k == null) return "ERR touche inconnue";
                long ms = a.length > 1 ? Long.parseLong(a[1]) : 200;
                k.setDown(true);
                TIMER.schedule(() -> mc.execute(() -> k.setDown(false)), Math.max(50, Math.min(ms, 60000)), TimeUnit.MILLISECONDS);
                return "OK " + a[0] + " " + ms + " ms";
            }
            case "look": {
                if (p == null) return "ERR pas en jeu";
                String[] a = arg.split("\\s+");
                p.setYRot(Float.parseFloat(a[0]));
                if (a.length > 1) p.setXRot(Math.max(-90, Math.min(90, Float.parseFloat(a[1]))));
                return "OK";
            }
            case "screenshot":
                Screenshot.grab(mc.gameDirectory, mc.getMainRenderTarget(), c -> System.out.println("[BotBench] " + c.getString()));
                return "OK capture dans " + mc.gameDirectory.getAbsolutePath() + "\\screenshots";
            case "closescreen":
                if (mc.screen == null) return "OK aucun écran";
                String n = mc.screen.getClass().getSimpleName();
                mc.setScreen(null);
                return "OK écran fermé (" + n + ")";
            case "disconnect":
                if (mc.level == null) return "ERR pas connecté";
                mc.disconnectWithProgressScreen();
                return "OK déconnecté";
            case "quit":
                mc.stop();
                return "OK fermeture";
            default:
                return "ERR commande inconnue (ping, status, chat, cmd, key, look, screenshot, closescreen, disconnect, quit)";
        }
    }

    private static KeyMapping key(Minecraft mc, String n) {
        switch (n.toLowerCase(Locale.ROOT)) {
            case "forward": case "avant": return mc.options.keyUp;
            case "back": case "arriere": return mc.options.keyDown;
            case "left": case "gauche": return mc.options.keyLeft;
            case "right": case "droite": return mc.options.keyRight;
            case "jump": case "saut": return mc.options.keyJump;
            case "sneak": case "accroupi": return mc.options.keyShift;
            case "sprint": return mc.options.keySprint;
            case "attack": case "attaque": return mc.options.keyAttack;
            case "use": case "utiliser": return mc.options.keyUse;
            default: return null;
        }
    }

    private static String esc(String s) { return s == null ? "" : s.replace("\\", "\\\\").replace("\"", "\\\""); }

    private static String status(Minecraft mc) {
        StringBuilder sb = new StringBuilder("{");
        sb.append("\"name\":\"").append(esc(mc.getUser().getName())).append('"');
        LocalPlayer p = mc.player;
        sb.append(",\"inGame\":").append(p != null && mc.level != null);
        ServerData sd = mc.getCurrentServer();
        if (sd != null) sb.append(",\"server\":\"").append(esc(sd.ip)).append('"');
        if (mc.screen != null) sb.append(",\"screen\":\"").append(esc(mc.screen.getClass().getSimpleName())).append('"');
        if (p != null && mc.level != null) {
            sb.append(String.format(Locale.ROOT, ",\"x\":%.2f,\"y\":%.2f,\"z\":%.2f,\"yaw\":%.1f,\"pitch\":%.1f",
                    p.getX(), p.getY(), p.getZ(), p.getYRot(), p.getXRot()));
            sb.append(String.format(Locale.ROOT, ",\"health\":%.1f,\"food\":%d", p.getHealth(), p.getFoodData().getFoodLevel()));
            sb.append(",\"dim\":\"").append(esc(mc.level.dimension().identifier().toString())).append('"');
        }
        return sb.append('}').toString();
    }
}
