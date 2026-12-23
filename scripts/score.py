"""NatureCalls original score. Run with Python, NumPy and SciPy. No samples."""
from pathlib import Path
import numpy as np
from scipy.signal import lfilter
from scipy.io.wavfile import write

RATE = 24000
OUT = Path(__file__).resolve().parents[1] / 'Assets/Resources/Audio/Orchestra'
OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(2833)
tau = 2 * np.pi


class Tape:
    def __init__(self, seconds):
        self.mix = np.zeros(round(seconds * RATE))

    def add(self, start, length, hz, gain, voice='reed', end=None):
        t = np.arange(round(length * RATE)) / RATE
        u = t / length
        bend = (end - hz) * u if end is not None else hz * (.018 * np.exp(-45*t) + .004 * np.sin(33*t))
        phase = tau * np.cumsum(hz + bend) / RATE
        s = np.sin
        env = np.minimum(1, t*230) * np.minimum(1, (length-t)*45)
        if voice in ('hat', 'brush', 'water', 'snare'):
            n = rng.normal(size=len(t))
            if voice == 'hat':
                x = np.diff(n, prepend=0) * .33
            else:
                x = lfilter([.17], [1, -.83], n)
                if voice == 'snare':
                    x += .35*s(phase)*np.exp(-32*t)
                if voice == 'water':
                    x *= (.75+.23*s(23*t+2*s(6*t))) * np.sin(np.pi*u)
            env *= np.exp(-5*u) if voice not in ('water', 'brush') else s(np.pi*u)
        elif voice == 'bell':
            x = s(phase) + .34*s(phase*2.76)*np.exp(-7*t) + .14*s(phase*4.1)
            env *= np.exp(-4*u)
        elif voice == 'pluck':
            x = s(phase + 1.6*s(phase)*np.exp(-22*t)) + .21*s(3*phase)
            env *= np.exp(-3*u)
        elif voice == 'brass':
            x = np.tanh(1.8*s(phase)+.6*s(2*phase)+.3*s(3*phase)) + .14*s(4*phase)
            env *= np.minimum(1, 42*t)*(.8+.2*np.cos(9*u))
        elif voice == 'reed':
            x = s(phase)+.32*s(3*phase)+.13*s(5*phase)+.15*s(2*phase)
            env *= np.minimum(1, 65*t)*(1-.38*u)
        elif voice == 'orbit':
            x = s(phase+.7*s(phase*2.002)*np.exp(-6*t))+.35*s(phase*.997)
            env *= np.exp(-2*u)
        else:
            x = s(phase)+.24*s(2*phase)
            env *= np.exp(-3*u)
        i = round(start * RATE)
        y = x * gain * env
        size = len(self.mix)
        i %= size
        count = min(len(y), size-i)
        self.mix[i:i+count] += y[:count]
        self.mix[:len(y)-count] += y[count:]

    def save(self, name, music=False):
        x = self.mix
        if music:
            # Circular early reflections keep the reverb tail across the bar line.
            x = x + sum(np.roll(x, delay)*gain for delay, gain in
                        [(997, .11), (1733, .07), (4500, .085), (9000, .042)])
        x = np.tanh(x * min(.88/max(abs(x)), (.122 if music else .15)/np.std(x)))
        assert np.isfinite(x).all() and .02 < np.std(x) < .17
        write(OUT/(name+'.wav'), RATE, np.round(x*32767).astype('<i2'))
        print(name, round(len(x)/RATE, 3), round(np.std(x), 3), round(max(abs(x)), 3))


# D minor turnaround. Two clipped D's, a vault to A, then a flat sixth and a sigh.
chords = [(38,3,7,10), (43,3,7,10), (36,4,7,10), (41,4,7,11),
          (34,4,7,11), (40,3,6,10), (33,4,7,10), (38,3,7,9)]
lines = [
    [74,74,0,81,82,81,0,77], [79,0,74,0,0,70,72,73],
    [72,72,0,79,81,79,0,76], [77,0,0,72,0,69,0,0],
    [70,0,74,77,81,0,79,77], [76,0,70,0,67,0,70,74],
    [73,0,76,79,82,0,81,73], [74,0,0,0,0,69,72,73]]
parts = dict(Menu=(100,'reed'), Room=(90,'bell'), Palace=(120,'pluck'),
             Prison=(120,'brass'), Space=(120,'orbit'), Gold=(120,'brass'),
             Silver=(80,'reed'), Sprint=(120,'bell'))


def score(name):
    bpm, lead = parts[name]
    beat = 60/bpm
    podium = name in ('Gold', 'Silver')
    bars = 4 if name == 'Sprint' else 8 if podium else 24
    tape = Tape(bars*4*beat)
    quiet = name == 'Room'
    swing = .13 if name in ('Menu','Room','Silver') else .035
    for bar in range(bars):
        idx = bar % 8
        section = bar // 8
        root, third, fifth, seventh = chords[idx]
        if name == 'Gold':
            third = 4 if idx in (0,7) else third
        def note(at, midi, length, volume, voice, bend=0):
            f = 440*2**((midi-69)/12)
            tape.add((bar*4+at)*beat, length*beat, f, volume, voice,
                     f*2**(bend/12) if bend else None)
        for j in range(4):
            at = bar*4+j
            if name == 'Sprint':
                for k in range(4):
                    tape.add((at+k/4)*beat, .083, 190, [.32,.11,.21,.11][k], 'snare' if k==0 else 'hat')
                tape.add(at*beat,.18,117,.36,'kick',39)
                note(j+.5, 81 if j%2 else 74, .22,.09,'bell')
                continue
            if not quiet and name != 'Silver':
                if j in (0,2) or name == 'Space':
                    tape.add(at*beat,.17,122,.43,'kick',32)
                if j % 2:
                    tape.add(at*beat,.19,202,.37,'snare',128)
                tape.add((at+.5+swing)*beat,.12,0,.14,'hat')
                if name == 'Prison' or idx == 6:
                    for k in (0,.25,.75):
                        tape.add((at+k)*beat,.1,180,.13,'snare',135)
            if j%2 == 0 or (not quiet and section != 1):
                bass = [0,12,fifth,7 if idx!=6 else 4][j]
                if j == 3:
                    bass = chords[(idx+1)%8][0]-root-1
                note(j,root+bass,.86,.38,'pluck' if name!='Space' else 'orbit')
            if j in (1,3) or (name=='Palace' and j==2):
                for key in (third,fifth,seventh):
                    note(j-.5+swing if name=='Space' else j, root+24+key,
                         .76 if quiet else .32, .082, 'orbit' if quiet else 'pluck')
            if name == 'Space' or (section==1 and not quiet):
                for k, degree in enumerate((0,fifth,third,seventh)):
                    note(j+k*.25,root+24+degree,.28,.06,'orbit')
        if name == 'Sprint':
            continue
        # A contrasting middle eight, then trade four-beat answers with the high bells.
        bridge = [
            [77,0,76,74,0,69,72,74], [70,0,0,74,77,0,0,0],
            [76,0,74,72,0,67,70,72], [69,0,0,72,76,0,0,0],
            [74,0,72,70,0,65,69,70], [67,0,70,0,74,76,77,79],
            [81,0,0,82,81,79,76,73], [74,0,0,0,0,0,0,0]]
        phrase = bridge[idx] if section == 1 else lines[idx]
        for i, key in enumerate(phrase):
            if not key or (quiet and idx%2 and i>2):
                continue
            pos = i*.5 + (swing if i%2 else 0)
            if name == 'Gold' and key==77:
                key += 1
            if section == 1:
                key -= 0 if name == 'Prison' else 12
            length = .29 if i<7 and phrase[i+1] else .75
            if name == 'Silver' and i==4:
                note(pos,key-12,1.25,.27,'brass',-5)
                continue
            solo = 'reed' if section == 1 and name in ('Palace','Prison') else lead
            if section == 2 and idx%2 and not quiet:
                solo = 'bell'
            note(pos,key-(12 if name in ('Prison','Silver') else 0),
                 1.25 if solo in ('bell','orbit') else length,.205,solo)
            if name == 'Gold' or (section == 2 and idx%2==0):
                note(pos,key-12,length,.13,'brass')
            if (idx%2 and i==2) or (section==2 and i==5):
                note(pos+.18,key+12,.65,.085,'bell')
        if name == 'Palace' and idx%2==0:
            note(1.35,80,.13,.11,'pluck')
        if idx==7:
            tape.add((bar*4+3)*beat,.45,0,.23,'brush')
    tape.save(name,True)


for title in parts:
    score(title)

# Each tuple specifies offset, duration, start Hz, amplitude, timbre and optional end Hz.
cues = {
    'Chip': [(0,.09,130,.75,'snare'),(.01,.24,1180,.36,'bell'),(.075,.18,820,.25,'bell')],
    'Rubble': [(i*.047,.13,220-23*i,.6/(1+i*.3),'snare',75) for i in range(4)],
    'Dose': [(i*.071,.13,235+90*i,.55,'kick',530+115*i) for i in range(4)],
    'Switch': [(0,.06,730,.5,'snare'),(.042,.095,380,.7,'pluck',490)],
    'Jam': [(0,.3,184,.55,'reed',98),(.13,.35,190,.52,'brass',103),(.2,.57,0,.7,'water')],
    'Hover': [(0,.065,810,.5,'bell')],
    'Click': [(0,.09,580,.8,'pluck',390),(.042,.08,1040,.42,'bell')],
    'Back': [(0,.15,550,.7,'pluck'),(.07,.16,367,.7,'pluck')],
    'Confirm': [(0,.19,587,.6,'bell'),(.075,.32,880,.8,'bell')],
    'Join': [(0,.14,294,.7,'reed'),(.11,.26,440,.65,'orbit')],
    'Leave': [(0,.32,440,.7,'reed',218)],
    'Ready': [(0,.18,440,.7,'pluck'),(.09,.18,587,.7,'pluck'),(.18,.31,880,.65,'bell')],
    'Start': [(0,.2,160,.65,'snare'),(.14,.17,294,.6,'brass'),(.32,.6,440,.55,'brass'),(.33,.6,587,.38,'brass')],
    'Tick': [(0,.115,960,.7,'pluck'),(0,.05,0,.25,'hat')],
    'Step': [(0,.094,138,.55,'kick',63),(0,.08,0,.65,'snare'),(.035,.09,380,.15,'pluck',210)],
    'Tumble': [(0,.32,468,.55,'reed',110),(.28,.27,170,.8,'kick',48),(.31,.24,0,.4,'snare')],
    'Charge': [(0,.43,120,.45,'reed',350),(.38,.19,368,.5,'pluck',490)],
    'Bullseye': [(0,.13,260,.75,'kick',780),(.07,.2,587,.6,'bell'),(.17,.44,880,.75,'bell')],
    'Miss': [(0,.15,186,.7,'kick',50),(.17,.22,310,.6,'reed',248),(.44,.38,232,.55,'brass',152)],
    'Wipe': [(0,.15,0,.7,'brush'),(.12,.13,0,.45,'brush')],
    'Scrub': [(0,.19,0,.8,'brush'),(.1,.13,600,.13,'pluck',330),(.19,.22,0,.5,'brush')],
    'Splash': [(0,.31,0,.8,'water'),(.01,.15,840,.26,'kick',280),(.115,.18,390,.3,'kick',730)],
    'Alarm': [(0,.3,240,.6,'reed',380),(.31,.24,240,.6,'reed',380)],
    'Task': [(i*.083,.32,f,.6,'bell') for i,f in enumerate([440,554,659,880])],
    'Cabinet': [(0,.15,220,.7,'pluck',112),(.09,.12,350,.4,'snare')],
    'Door': [(0,.25,190,.25,'reed',321),(.22,.18,97,.8,'kick',53),(.23,.11,90,.5,'snare')],
    'Throw': [(0,.32,0,.85,'brush'),(0,.24,610,.13,'orbit',140)],
    'Release': [(0,.12,145,.7,'kick',86),(.07,.11,220,.45,'pluck')],
    'Pickup': [(0,.12,350,.7,'pluck',490),(.07,.22,699,.6,'bell')],
    'Feedback': [(0,.11,201,.7,'reed',145)],
    'Flush': [(0,1.86,0,1,'water'),(0,.28,140,.4,'kick',50)] +
             [(.46+i*.119,.13,240+32*i,.19,'kick',500+48*i) for i in range(10)],
    'Royal': [(i*.13,.115 if i<3 else .59,f,.6,'brass') for i,f in enumerate([294,294,440,587])] +
             [(.39,.59,440,.43,'brass'),(.39,.59,293,.42,'brass')],
    # A drop into the bowl: the surface breaks, then trapped air bubbles rise in pitch. Kept last so
    # its noise does not shift the random stream of the cues above.
    'Ripple': [(0,.36,0,.62,'water'),(.012,.12,430,.62,'kick',1020),
               (.13,.1,650,.34,'kick',1320),(.235,.085,520,.2,'kick',980)],
    # The Palace bell and what follows it. Also after everything older, for the same reason.
    'Bell': [(t,2.1,f,g,'bell') for t in (0,.95) for f,g in ((196,.8),(247,.42),(392,.3))] +
            [(t,.16,98,.7,'kick',52) for t in (0,.95)],
    'Rumble': [(i*.21,.42,72+9*(i%3),.6,'reed',46+14*(i%2)) for i in range(11)] +
              [(.18+i*.37,.2,130+40*(i%2),.35,'kick',62) for i in range(6)],
    'Spray': [(0,.5,0,1,'water'),(.02,.42,96,.5,'reed',61),(.09,.2,320,.3,'kick',120),(.27,.17,260,.26,'kick',95)],
}
for name, events in cues.items():
    tape = Tape(max(e[0]+e[1] for e in events)+.005)
    for event in events:
        tape.add(*event)
    tape.save(name)
