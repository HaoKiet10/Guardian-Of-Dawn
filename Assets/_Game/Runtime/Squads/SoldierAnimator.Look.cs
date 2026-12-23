using System.Collections;
using UnityEngine;

namespace GuardianOfDawn
{
    // The soldier drawn from a SoldierLook (8 and 16 headings, one look per rank): he turns by degrees, his feet
    // keep to the road he covers, the weapon comes up before he fights, and a blow or a shot plays to its end.
    public partial class SoldierAnimator
    {
        private const float TurnSpeed = 520f;
        // The weapon up or down, the gun to the shoulder and off it, in shares a second.
        private const float GuardSpeed = 6f, RaiseSpeed = 6f, LowerSpeed = 9f;
        // He stays on guard this long after the last wax.
        private const float AlertSeconds = 1.5f;
        // Wrench turns a second, and weld flashes in one turn.
        private const float WorkSpeed = 1.15f;
        private const int WeldsPerTurn = 9;

        public SoldierLook Look { get; private set; }
        // Sheet degrees: 0 = S, 90 = E, 180 = N, 270 = W.
        public float Heading { get; private set; }
        public bool IsWorking { get; private set; }
        public float HeadHeight => Look != null ? Look.HeadHeight : 0.62f;
        public Vector2 MuzzlePosition => (Vector2)this.transform.position + (Look != null ? Look.MuzzleAt(Heading) : Vector2.up * 0.3f);
        // How far his feet have carried him, in full strides.
        public float Strides { get; private set; }

        private float wantedHeading;
        private float restHeading;
        private float guard;
        private float raise;
        private bool closeFight;
        private float alertUntil = float.NegativeInfinity;
        private float aimedAt = float.NegativeInfinity;
        private float shotAge = float.PositiveInfinity;
        private float blowAge = float.PositiveInfinity;
        private Vector2 blowWay;
        private float workTurns;

        private const float BlowTotal = SoldierLook.BlowSeconds + SoldierLook.BlowHold;

        // Puts on the look of a rank (null: the older drawings).
        public void Wear(SoldierLook look)
        {
            if (IsDying || this.body == null) return;
            Look = look != null && look.IsComplete ? look : null;
            if (this.animator != null) this.animator.enabled = Look == null;
            if (Look == null) return;
            // Drawn at their real size, like the wax; the prefab's scale was for the older, smaller drawings.
            this.transform.localScale = Vector3.one;
            this.body.flipX = false;
            this.body.transform.localRotation = Quaternion.identity;
            if (this.flash != null) this.flash.enabled = false;
            ApplyLook(0f);
        }

        // Turns him toward `direction` and brings his weapon up; true once a blow (close) or a shot may start.
        public bool Aim(Vector2 direction, bool close)
        {
            if (Look == null) return true;
            this.alertUntil = Time.time + AlertSeconds;
            this.aimedAt = Time.time;
            this.closeFight = close;
            IsWorking = false;
            if (this.blowAge < BlowTotal) return false;
            if (this.shotAge >= SoldierLook.RecoilSeconds) Want(SoldierLook.HeadingOf(direction), close ? 45f : 22.5f, close ? 30f : 15f);
            bool turned = Mathf.Abs(Mathf.DeltaAngle(Heading, this.wantedHeading)) < 1f;
            return turned && this.guard >= 1f && (close ? this.raise <= 0f : this.raise >= 1f);
        }

        // Looks a new way only when it is clearly another heading, so he does not flicker between two.
        private void Want(float heading, float step, float slack)
        {
            bool onStep = Mathf.Abs(Mathf.DeltaAngle(this.wantedHeading, Mathf.Round(this.wantedHeading / step) * step)) < 0.1f;
            if (onStep && Mathf.Abs(Mathf.DeltaAngle(this.wantedHeading, heading)) <= slack) return;
            this.wantedHeading = Mathf.Repeat(Mathf.Round(heading / step) * step, 360f);
        }

        public void PlayBlow(Vector2 direction)
        {
            Face(direction);
            if (Look == null)
            {
                PlayFire(direction);
                return;
            }
            this.blowAge = 0f;
            this.blowWay = direction;
        }

        public void ShowHit(Vector2 at, Vector2 direction, bool kill)
        {
            if (Look != null && Look.Effects != null) Look.Effects.Hit(Look, at, direction, kill ? 1.35f : 1f);
        }

        // Sparks where a wax's blow meets his guard.
        public void ShowGuard(Vector2 from)
        {
            if (Look == null || Look.Effects == null || IsDying) return;
            Vector2 way = from - (Vector2)this.transform.position;
            Look.Effects.Block((Vector2)this.transform.position + way * 0.55f + Vector2.up * 0.22f, way.normalized);
        }

        // Công binh mending something in `direction`.
        public void Work(Vector2 direction)
        {
            Face(direction);
            if (Look == null || !Look.HasWork) return;
            Want(SoldierLook.HeadingOf(direction), 45f, 30f);
            if (!IsWorking) this.workTurns = 0f;
            IsWorking = true;
        }

        // Which way he watches while he stands with nothing to fight.
        public void Watch(Vector2 direction) => this.restHeading = SoldierLook.HeadingOf(direction);

        public void StopWork() => IsWorking = false;

        private void ApplyLook(float delta)
        {
            Transform tr = this.body.transform;
            bool moving = this.velocity.sqrMagnitude > 1e-4f;
            bool striking = this.blowAge < BlowTotal;
            Vector2 offset = Vector2.zero;
            Walking = false;
            Pose = SoldierPose.Idle;

            float shotBefore = this.shotAge, blowBefore = this.blowAge;
            this.shotAge += delta;
            this.blowAge += delta;

            if (moving)
            {
                IsWorking = false;
                this.guard = this.raise = 0f;
                this.shotAge = this.blowAge = float.PositiveInfinity;
                Want(SoldierLook.HeadingOf(this.velocity), 45f, 28f);
                Strides += this.velocity.magnitude * delta / Look.Stride;
                Walking = true;
            }
            else if (this.guard <= 0f && !IsWorking && FeetApart(out float left))
            {
                // Stopping: the feet finish their step first.
                Strides += Mathf.Min(left, delta * 2.4f);
                Walking = true;
            }
            Heading = Mathf.MoveTowardsAngle(Heading, this.wantedHeading, TurnSpeed * delta);
            Heading = Mathf.Repeat(Heading, 360f);

            if (Walking) this.body.sprite = Look.Walk(Heading, Strides);
            else if (IsWorking)
            {
                float before = this.workTurns;
                this.workTurns += WorkSpeed * delta;
                this.body.sprite = Look.Work(Heading, this.workTurns);
                if (Look.Effects != null && Mathf.FloorToInt(before * WeldsPerTurn) != Mathf.FloorToInt(this.workTurns * WeldsPerTurn))
                    Look.Effects.Weld((Vector2)this.transform.position + Look.WeldAt(Heading));
            }
            else
            {
                bool alert = Time.time < this.alertUntil;
                this.guard = Mathf.MoveTowards(this.guard, alert ? 1f : 0f, GuardSpeed * delta);
                bool gunUp = alert && !this.closeFight && this.guard >= 1f && Time.time - this.aimedAt < 0.3f;
                this.raise = Mathf.MoveTowards(this.raise, gunUp ? 1f : 0f, (gunUp ? RaiseSpeed : LowerSpeed) * delta);
                // Weapon down: half headings are only drawn on guard.
                if (!alert && this.guard <= 0f) this.wantedHeading = Mathf.Repeat(Mathf.Round(this.restHeading / 45f) * 45f, 360f);

                if (striking)
                {
                    Pose = SoldierPose.Fire;
                    float played = Played(this.blowAge);
                    this.body.sprite = Look.Blow(Heading, played);
                    offset = Reach(played) * new Vector2(this.blowWay.x, this.blowWay.y * 0.7f);
                    if (blowBefore < 0.19f && this.blowAge >= 0.19f && this.definition.IsShielded && Look.Effects != null)
                        Look.Effects.Push((Vector2)this.transform.position + this.blowWay * 0.25f + Vector2.up * 0.22f, this.blowWay);
                }
                else if (this.raise > 0f)
                {
                    Pose = this.shotAge < SoldierLook.RecoilSeconds ? SoldierPose.Fire : SoldierPose.Idle;
                    this.body.sprite = Look.Shot(Heading, this.raise, this.shotAge);
                }
                else this.body.sprite = Look.Stand(Heading, this.guard);
            }

            float t = Time.time, pop = 1f;
            if (t < this.skillUntil)
            {
                Pose = SoldierPose.Skill;
                if (t - this.skillStart < this.skillPopTime)
                    pop = 1f + (this.skillPop - 1f) * Mathf.Sin(Ease.OutCubic((t - this.skillStart) / this.skillPopTime) * Mathf.PI);
            }
            tr.localPosition = offset;
            tr.localScale = new Vector3(pop, pop, 1f);
            this.body.sortingOrder = SortOrder.ForY(this.transform.position.y);
            this.body.color = Color.Lerp(Color.white, this.rankUpTint, 1f - Mathf.Clamp01((t - this.rankUpStart) / this.rankUpTime));
        }

        // True in the middle of a step; `left` is the share of a stride until both feet are down again.
        private bool FeetApart(out float left)
        {
            float step = Mathf.Repeat(Strides, 0.5f);
            left = 0.5f - step;
            return step > 0.02f && step < 0.485f;
        }

        // The blow stops for a moment as it lands.
        private static float Played(float age)
        {
            if (age < SoldierLook.BlowHit) return age;
            return Mathf.Max(SoldierLook.BlowHit, age - SoldierLook.BlowHold);
        }

        // He leans back, throws himself forward, and comes back to his place.
        private static float Reach(float t)
        {
            const float windUp = 0.19f;
            if (t >= SoldierLook.BlowSeconds) return 0f;
            if (t < windUp) return -0.05f * Ease.OutCubic(t / windUp);
            if (t < SoldierLook.BlowHit) return -0.05f + 0.17f * (t - windUp) / (SoldierLook.BlowHit - windUp);
            return 0.12f * (1f - Ease.OutCubic((t - SoldierLook.BlowHit) / (SoldierLook.BlowSeconds - SoldierLook.BlowHit)));
        }

        // Struck down: he reels, falls on his back, bounces once and lies still; then a light rises and he fades.
        private IEnumerator DieDrawn()
        {
            Transform tr = this.body.transform;
            tr.localPosition = Vector3.zero;
            tr.localScale = Vector3.one;
            this.transform.SetParent(null, true); // the squad may walk on; he stays where he fell
            Vector2 feet = this.transform.position;
            this.body.sortingOrder = SortOrder.ForY(feet.y);
            this.body.color = Color.white;
            SoldierEffects effects = Look.Effects;
            if (effects != null) effects.Slain(feet, HeadHeight);
            bool landed = false, rose = false;
            for (float time = 0f; time < SoldierLook.FallGone; time += Time.deltaTime * (time < 0.09f ? 0.5f : 1f))
            {
                this.body.sprite = Look.Fall(Heading, time);
                if (!landed && time >= SoldierLook.FallLands)
                {
                    landed = true;
                    if (effects != null) effects.Thud(feet);
                }
                if (!rose && time >= 1.25f)
                {
                    rose = true;
                    if (effects != null) effects.Rise(feet);
                }
                float fade = Mathf.Clamp01((time - SoldierLook.FallFades) / (SoldierLook.FallGone - SoldierLook.FallFades));
                this.body.color = new Color(1f, 1f, 1f, 1f - fade);
                yield return null;
            }
            Destroy(this.gameObject);
        }
    }
}
