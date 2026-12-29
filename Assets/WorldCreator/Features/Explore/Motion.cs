namespace WorldCreator.Explore
{
    /// <summary>Up and down: gravity, a jump, and a slow glide while the jump key stays held.</summary>
    public static class Motion
    {
        public const float WalkSpeed = 2.2f;
        public const float GlideSpeed = 3.4f;
        public const float JumpSpeed = 4.6f;
        public const float Gravity = 13f;
        public const float GlideFall = 0.8f;
        public const float MaxFall = 9f;

        /// <summary>Vertical speed for this step.</summary>
        public static float Vertical(float speed, bool grounded, bool jumpPressed, bool jumpHeld, float dt)
        {
            if (grounded)
            {
                if (jumpPressed) return JumpSpeed;
                if (speed <= 0f) return -1.5f; // stay pressed to the ground on stairs
            }
            speed -= Gravity * dt;
            float limit = IsGliding(speed, grounded, jumpHeld) ? GlideFall : MaxFall;
            return speed < -limit ? -limit : speed;
        }

        public static bool IsGliding(float speed, bool grounded, bool jumpHeld) => !grounded && jumpHeld && speed < 0f;
    }
}
