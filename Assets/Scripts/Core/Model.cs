// RAILINE model sınıfları (JS'teki nesne literalleri).
using System;
using System.Collections.Generic;

namespace Railine
{
    public class City { public string n; public string countryId; public double X, Y; public bool h; }

    public class Edge
    {
        public int a, b, kl;            // kl: 0 normal, 1 hızlı tren, 2 maglev
        public List<P2> pts = new List<P2>();
        public int km;
        public string col;              // null = varsayılan
        public double rev, t0;
        public double bs = -1, be = -1; // inşaat başlangıç/bitiş (oyun dakikası)
        public bool done, el, seaCrossing;
        public double eb = -1, ee = -1; // elektrifikasyon başlangıç/bitiş
        public bool HasEE { get { return ee >= 0; } }
    }

    public enum TState { Wait, Idle, Queue, Run }

    public class Pax { public double m; public int bs; public double k; public int j; public int i; }

    // Tren tipi bilgisi (yolcu, yük ve turistik için ortak)
    public class TInfo
    {
        public string n, col;
        public double cap, sp, cost, ox;
        public int S, Z; public double fm;
    }

    public class TX { public int cfg, exK, exY; }

    public class Train
    {
        public string trainId, ownerCountryId;
        public int ty; public string name;
        public List<int> P = new List<int>(); public List<bool> st = new List<bool>(); public List<double> K = new List<double>();
        public int idx, dir = 1; public double p; public TState state = TState.Wait; public double dwell = .3;
        public List<Pax> g = new List<Pax>();
        public double rev, cost, age, dep, lsum;
        public char kind = 'p';
        public double price; public double[] ts = new double[2];
        public double load; public List<int> sched = new List<int>();
        public TX x; public TInfo spec; public double need;
        public double next; public bool hold; public double broken;
        public Req req; public int oi;
        public double sx, sy; // ekranda çizildiği konum (görünüm tarafından yazılır)
    }

    public class Ev { public string t, msg, k, countryId; public Train targetTrain; public double until, actionCost; public int[] c; }
    // tier: 0 standart, 1 acil teslimat, 2 uzun mesafe sözleşmesi.
    public class Req { public int id, ci, to, tier; public string ownerCountryId, cargoName; public double tons, exp, cargoRate; }
    public class Floater { public double X, Y, t; public string s; }

    [Serializable]
    public class Quest { public string k; public double t, b, r, u; public bool d; }

    [Serializable]
    public class Stats
    {
        public double earn, rails, km, elec, yhtKm, magKm, trainsBought, unl, up, plats, orders, ontime, port, events, hubs, bay, celeb, qdone, maxMoney;
        public double[] cargo = new double[3];
    }

    // Formlar (arayüzdeki seçimler)
    public class PForm { public int a, b, ty, edit = -1; public string name = ""; public HashSet<int> on; public List<int> sched = new List<int>(); }
    public class TForm { public int a, b, tpl = -1, ty = 1, cfg = 2, exK, exY, edit = -1; public string name = ""; public HashSet<int> on; public List<int> sched = new List<int>(); }
    public class FForm { public int req = -1, orig = -1, tr = -1, home, ty; public string name = ""; }
    public class RForm { public int a, b; }

    // ---- Kayıt ----
    [Serializable]
    public class SEdge { public int a, b, kl, el, done; public bool seaCrossing; public string col; public double bs, be, eb, ee; public double[] pts; }

    [Serializable]
    public class STrain
    {
        public string trainId, ownerCountryId;
        public int ty; public string name; public int[] P; public bool[] st; public int[] sched; public string kind;
        public double price; public int cfg, exK, exY;
    }

    [Serializable]
    public class SaveData
    {
        public double m, d, gt, ftons, tourists;
        public string countryId;
        public int[] lv; public int tu, mu;
        public SEdge[] E; public Stats st;
        public string[] ach; public Quest[] q;
        public int[] hubs; public int[] pl;
        public STrain[] tr;
    }
}
