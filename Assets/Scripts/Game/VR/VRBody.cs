// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Full player body: torso hung below the headset, arms solved to the tracked gauntlets
//                  (or relaxed at the sides in classic mode), and legs that walk, crouch and jump with the player.
//                  Dressed in the equipped armour and clothing (see VRBodyAppearance).
//                  Hidden while riding, swimming or dead, where Daggerfall shows no body either.
//

using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    [DefaultExecutionOrder(-100)]
    public class VRBody : MonoBehaviour
    {
        // Head pivots on the neck: from the eyes, the top of the spine is down and back in head space,
        // then the base of the neck hangs straight below it
        static readonly Vector3 eyeToNeckPivot = new Vector3(0f, -0.1f, -0.1f);
        const float neckPivotToBase = 0.07f;
        const float neckBaseBack = 0.03f;
        const float minHipHeight = 0.42f;           // Pelvis never sinks lower; the torso leans forward instead
        const float bodyTurnDeadzone = 45f;          // Head can turn this far before the shoulders follow
        const float maxLimbStretch = 1.12f;
        const float appearanceInterval = 0.5f;
        const float footSplay = 8f;

        Transform root;
        Transform torso;
        GameObject chestPicture;
        Material chestPictureMaterial;
        readonly Transform[] upperArms = new Transform[2];
        readonly Transform[] forearms = new Transform[2];
        readonly Transform[] restHands = new Transform[2];
        readonly Transform[] thighs = new Transform[2];
        readonly Transform[] shins = new Transform[2];
        readonly Transform[] feet = new Transform[2];

        readonly Transform[] pauldrons = new Transform[2];
        Transform cloak;
        Transform robe;
        Mesh tunicMesh, cuirassMesh, shinBootMesh, shinBareMesh, thighMesh, thighArmourMesh, shinArmourMesh;

        Material chest, under, legs, boots, skin, gloves, cloakCloth, robeCloth;
        readonly Material[] sleeves = new Material[2];
        readonly Material[] pauldronMetal = new Material[2];
        int appearanceVersion = -1;
        float nextAppearanceCheck;

        float bodyYaw;                               // Tracking-space heading, so snap turns carry the body along
        bool yawInitialized;
        float gaitPhase;
        float stride;
        float walkSpeed;
        Vector3 moveDirection = Vector3.forward;
        int lastGaitFrame = -1;
        readonly VRFootPlanter footPlanter = new VRFootPlanter();
        readonly Vector3[] underHips = new Vector3[2];
        Vector3 groundVelocity;
        bool grounded;
        bool stepFeet;

        public static VRBody Instance { get; private set; }

        /// <summary>
        /// Torso, posed each frame: origin at the pelvis, +X the player's left, +Y the chest, +Z up the spine, scaled
        /// with the body. Things carried on the body (the sheathed weapon) attach here.
        /// </summary>
        public Transform Torso { get { return torso; } }

        public bool Visible { get { return root && root.gameObject.activeInHierarchy; } }

        /// <summary>Elbow and wrist ends of the visible left or right forearm and its scale, for things worn on it.</summary>
        public bool TryGetForearm(bool left, out Vector3 elbow, out Vector3 wrist, out float scale)
        {
            // Index 0 is the right side
            Transform forearm = forearms[left ? 1 : 0];
            elbow = wrist = Vector3.zero;
            scale = 1f;
            if (!Visible || !forearm || !forearm.gameObject.activeInHierarchy)
                return false;
            elbow = forearm.position;
            wrist = forearm.TransformPoint(new Vector3(0, 0, VRBodyMeshes.ForearmLength));
            scale = forearm.lossyScale.x;
            return true;
        }

        void Awake()
        {
            Instance = this;
            root = new GameObject("VR Body").transform;
            root.SetParent(transform, false);

            chest = VRMaterials.CreateWeapon(Color.gray, 0f, 0.2f);
            under = VRMaterials.CreateWeapon(Color.gray, 0f, 0.2f);
            legs = VRMaterials.CreateWeapon(Color.gray, 0f, 0.2f);
            boots = VRMaterials.CreateWeapon(Color.gray, 0f, 0.3f);
            skin = VRMaterials.CreateWeapon(Color.gray, 0f, 0.25f);
            gloves = VRMaterials.CreateWeapon(Color.gray, 0f, 0.3f);
            cloakCloth = VRMaterials.CreateWeapon(Color.gray, 0f, 0.15f);
            robeCloth = VRMaterials.CreateWeapon(Color.gray, 0f, 0.15f);
            Material leather = VRMaterials.CreateWeapon(new Color(0.22f, 0.14f, 0.08f), 0f, 0.3f);
            // Reason: high metalness mirrored the sky cubemap and flashed when the head turned
            Material brass = VRMaterials.CreateWeapon(new Color(0.72f, 0.56f, 0.25f), 0.35f, 0.4f);
            Material steel = VRMaterials.CreateWeapon(new Color(0.6f, 0.61f, 0.64f), 0.9f, 0.7f);
            new VRSurface(new Color(0.22f, 0.14f, 0.08f), 0f, 0.3f, VRArmorKind.Leather).ApplyTo(leather);

            tunicMesh = VRBodyMeshes.Build(VRBodyMeshes.Part.Torso);
            cuirassMesh = VRBodyMeshes.Build(VRBodyMeshes.Part.Cuirass);
            shinBootMesh = VRBodyMeshes.Build(VRBodyMeshes.Part.Shin);
            shinBareMesh = VRBodyMeshes.Build(VRBodyMeshes.Part.ShinBare);
            torso = CreatePart("Torso", tunicMesh, chest, leather, brass, under);
            Mesh upperArm = VRBodyMeshes.Build(VRBodyMeshes.Part.UpperArm);
            Mesh forearm = VRBodyMeshes.Build(VRBodyMeshes.Part.Forearm);
            Mesh thigh = thighMesh = VRBodyMeshes.Build(VRBodyMeshes.Part.Thigh);
            thighArmourMesh = VRBodyMeshes.Build(VRBodyMeshes.Part.ThighArmour);
            shinArmourMesh = VRBodyMeshes.Build(VRBodyMeshes.Part.ShinArmour);
            Mesh foot = VRBodyMeshes.Build(VRBodyMeshes.Part.Foot);

            for (int i = 0; i < 2; i++)
            {
                sleeves[i] = VRMaterials.CreateWeapon(Color.gray, 0f, 0.2f);
                upperArms[i] = CreatePart("Upper Arm", upperArm, sleeves[i], leather, brass, skin);
                forearms[i] = CreatePart("Forearm", forearm, sleeves[i], leather, brass, skin);
                // Index 0 is the right side; the fist mesh is modelled as a left hand, so the right one is mirrored
                restHands[i] = CreatePart("Rest Hand", VRWeaponMeshes.Build(VRWeaponMeshes.Model.Fist, i == 0), steel, leather, brass, gloves);
                thighs[i] = CreatePart("Thigh", thigh, legs, leather, brass, skin);
                shins[i] = CreatePart("Shin", shinBootMesh, legs, boots, brass, skin);
                feet[i] = CreatePart("Foot", foot, boots, leather, brass, skin);

                // Pauldrons ride on the torso; torso +X is the player's left, +Y the chest, +Z the spine
                pauldronMetal[i] = VRMaterials.CreateWeapon(Color.gray, 0f, 0.2f);
                pauldrons[i] = CreatePart(i == 0 ? "Right Pauldron" : "Left Pauldron", VRBodyMeshes.Build(VRBodyMeshes.Part.Pauldron, i == 1), pauldronMetal[i], leather, brass, under);
                pauldrons[i].SetParent(torso, false);
                pauldrons[i].localPosition = new Vector3((i == 0 ? -1f : 1f) * VRBodyMeshes.ShoulderHalfWidth, 0f, VRBodyMeshes.ShoulderHeight);
                pauldrons[i].localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            }

            cloak = CreatePart("Cloak", VRBodyMeshes.BuildCloak(), cloakCloth);
            cloak.SetParent(torso, false);
            robe = CreatePart("Robe", VRBodyMeshes.Build(VRBodyMeshes.Part.Robe), robeCloth, leather, brass, under);
            robe.SetParent(torso, false);

            root.gameObject.SetActive(false);
        }

        /// <summary>Dresses the body in the current outfit: colours, patterns and which armour pieces show.</summary>
        void ApplyOutfit()
        {
            VRBodyAppearance.Chest.ApplyTo(chest);
            VRBodyAppearance.Under.ApplyTo(under);
            VRBodyAppearance.RightSleeve.ApplyTo(sleeves[0]);
            VRBodyAppearance.LeftSleeve.ApplyTo(sleeves[1]);
            VRBodyAppearance.Legs.ApplyTo(legs);
            VRBodyAppearance.Feet.ApplyTo(boots);
            VRBodyAppearance.Skin.ApplyTo(skin);
            VRBodyAppearance.Gloves.ApplyTo(gloves);
            VRBodyAppearance.RightPauldron.ApplyTo(pauldronMetal[0]);
            VRBodyAppearance.LeftPauldron.ApplyTo(pauldronMetal[1]);
            VRBodyAppearance.Cloak.ApplyTo(cloakCloth);
            VRBodyAppearance.Robe.ApplyTo(robeCloth);

            // Reason: leather and mail cuirasses on the shirt-shaped torso only changed its colour, which players
            // could not tell apart from clothes; every cuirass gets the armoured shape, patterned by its material
            torso.GetComponent<MeshFilter>().sharedMesh = VRBodyAppearance.HasCuirass ? cuirassMesh : tunicMesh;
            pauldrons[0].gameObject.SetActive(VRBodyAppearance.HasRightPauldron);
            pauldrons[1].gameObject.SetActive(VRBodyAppearance.HasLeftPauldron);
            cloak.gameObject.SetActive(VRBodyAppearance.HasCloak);
            robe.gameObject.SetActive(VRBodyAppearance.HasRobe);
            if (chestPicture)
                chestPicture.SetActive(false);
            bool greaves = VRBodyAppearance.HasGreaves;
            Mesh shin = greaves ? shinArmourMesh : (VRBodyAppearance.TallBoots ? shinBootMesh : shinBareMesh);
            for (int i = 0; i < 2; i++)
            {
                shins[i].GetComponent<MeshFilter>().sharedMesh = shin;
                thighs[i].GetComponent<MeshFilter>().sharedMesh = greaves ? thighArmourMesh : thighMesh;
            }
        }

        void OnEnable()
        {
            if (VRCameraRig.Instance)
                VRCameraRig.Instance.PoseApplied += Pose;
        }

        void OnDisable()
        {
            if (VRCameraRig.Instance)
                VRCameraRig.Instance.PoseApplied -= Pose;
            if (root)
                root.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            if (Time.unscaledTime >= nextAppearanceCheck)
            {
                nextAppearanceCheck = Time.unscaledTime + appearanceInterval;
                VRBodyAppearance.Refresh();
            }

            if (appearanceVersion != VRBodyAppearance.Version)
            {
                appearanceVersion = VRBodyAppearance.Version;
                ApplyOutfit();
            }
        }

        Transform CreatePart(string name, Mesh mesh, params Material[] materials)
        {
            GameObject go = new GameObject("VR Body " + name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        static bool ShouldShow()
        {
            // Classic mode looks like the flat game: no body, only Daggerfall's 2D weapon hands
            if (!VRSession.Config.ShowBody || VRClassicMode.Active || !GameManager.HasInstance)
                return false;
            GameManager gm = GameManager.Instance;
            if (!gm.PlayerObject || !gm.PlayerController || !gm.PlayerMotor || gm.PlayerEntity == null)
                return false;
            if (gm.PlayerEntity.CurrentHealth <= 0 || gm.PlayerMotor.IsRiding || gm.PlayerMotor.IsSwimming)
                return false;
            VRCameraRig rig = VRCameraRig.Instance;
            return rig && rig.Camera && VRDevices.Instance != null && VRDevices.Instance.HeadValid;
        }

        /// <summary>Runs after every head pose update (LateUpdate and just before rendering).</summary>
        void Pose()
        {
            bool show = ShouldShow();
            if (root.gameObject.activeSelf != show)
                root.gameObject.SetActive(show);
            if (!show)
            {
                yawInitialized = false;
                footPlanter.Reset();
                return;
            }

            VRCameraRig rig = VRCameraRig.Instance;
            float scale = Mathf.Clamp(VRSession.Config.BodyScale, 0.7f, 1.3f);
            if (lastGaitFrame != Time.frameCount)
            {
                lastGaitFrame = Time.frameCount;
                UpdateHeading();
                UpdateGait(scale);
            }

            Quaternion heading = Quaternion.Euler(0, rig.Yaw + bodyYaw, 0);
            Vector3 forward = heading * Vector3.forward;
            Vector3 right = heading * Vector3.right;
            float feetY = FeetHeight();

            // Reason: hanging the torso straight from the eyes pushed it forward whenever the player looked down
            // (the eyes swing forward around the neck); pivoting from the neck keeps the chest under the player.
            // When crouching low the hips stay up and the torso leans forward.
            Transform eyes = rig.Camera.transform;
            Vector3 neckPivot = eyes.position + eyes.rotation * eyeToNeckPivot * scale;
            Vector3 neck = neckPivot - Vector3.up * neckPivotToBase * scale - forward * neckBaseBack * scale;
            float torsoLength = VRBodyMeshes.TorsoLength * scale;
            Vector3 pelvis = neck - Vector3.up * torsoLength;
            float minPelvisY = feetY + minHipHeight * scale;
            if (pelvis.y < minPelvisY)
            {
                float drop = Mathf.Max(neck.y - minPelvisY, 0f);
                float back = Mathf.Sqrt(Mathf.Max(torsoLength * torsoLength - drop * drop, 0f));
                pelvis = neck - Vector3.up * drop - forward * back;
            }

            torso.SetPositionAndRotation(pelvis, Quaternion.LookRotation(neck - pelvis, forward));
            torso.localScale = Vector3.one * scale;
            // Torso mesh is symmetric; its local +X is the player's left because +Y is the chest and +Z the spine
            Vector3 chestForward = torso.up;
            Vector3 spine = torso.forward;

            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? 1f : -1f;
                Vector3 outward = right * sign;
                Vector3 shoulder = pelvis + spine * VRBodyMeshes.ShoulderHeight * scale + outward * VRBodyMeshes.ShoulderHalfWidth * scale;
                PoseArm(side, shoulder, outward, chestForward, spine, scale);
            }

            Vector3[] hips = new Vector3[2];
            for (int side = 0; side < 2; side++)
            {
                Vector3 outward = right * (side == 0 ? 1f : -1f);
                hips[side] = pelvis + outward * VRBodyMeshes.HipHalfWidth * scale;
                underHips[side] = new Vector3(hips[side].x, feetY, hips[side].z) + outward * 0.015f * scale;
            }
            if (stepFeet)
            {
                stepFeet = false;
                footPlanter.Update(underHips, groundVelocity, grounded, scale, Time.deltaTime);
            }
            for (int side = 0; side < 2; side++)
                PoseLeg(side, hips[side], forward, scale);
        }

        void PoseArm(int side, Vector3 shoulder, Vector3 outward, Vector3 chestForward, Vector3 spine, float scale)
        {
            float upperLength = VRBodyMeshes.UpperArmLength * scale;
            float foreLength = VRBodyMeshes.ForearmLength * scale;
            bool isMainHand = (side == 0) != VRSession.Config.LeftHanded;

            Vector3 wrist = Vector3.zero, toElbow = Vector3.zero, backOfHand = Vector3.zero;
            VRWeaponModels models = VRWeaponModels.Instance;
            bool tracked = models && models.TryGetWrist(isMainHand, out wrist, out toElbow, out backOfHand);
            if (!tracked)
            {
                // Relaxed arm hanging at the side
                wrist = shoulder - spine * (upperLength + foreLength) * 0.95f + outward * 0.05f * scale + chestForward * 0.04f * scale;
                toElbow = spine;
                backOfHand = outward;
            }

            // Reason: elbows bend outward and down; following the cuff direction keeps the forearm in line with the wrist
            Vector3 pole = wrist + toElbow * foreLength + (outward - Vector3.up * 0.5f) * 0.15f * scale;
            Vector3 elbow, end;
            SolveTwoBone(shoulder, wrist, upperLength, foreLength, pole, out elbow, out end);
            PlaceSegment(upperArms[side], shoulder, elbow, pole, VRBodyMeshes.UpperArmLength, scale);
            PlaceSegment(forearms[side], elbow, end, pole, VRBodyMeshes.ForearmLength, scale);

            Transform restHand = restHands[side];
            if (restHand.gameObject.activeSelf == tracked)
                restHand.gameObject.SetActive(!tracked);
            if (!tracked)
                PlaceRestHand(restHand, side == 0, end, (elbow - end).normalized, backOfHand, scale);
        }

        void PoseLeg(int side, Vector3 hip, Vector3 forward, float scale)
        {
            // Reason: a foot swinging on a sine under the hip slid on the ground like skating. The planter keeps
            // each foot where it landed and steps it ahead in turn, like a person walking.
            Vector3 ankle = footPlanter.Foot(side) + Vector3.up * (VRBodyMeshes.AnkleHeight * scale + footPlanter.Lift(side));
            Vector3 pole = hip + forward * 0.45f + Vector3.up * 0.12f * scale;
            Vector3 knee, end;
            SolveTwoBone(hip, ankle, VRBodyMeshes.ThighLength * scale, VRBodyMeshes.ShinLength * scale, pole, out knee, out end);
            PlaceSegment(thighs[side], hip, knee, pole, VRBodyMeshes.ThighLength, scale);
            PlaceSegment(shins[side], knee, end, pole, VRBodyMeshes.ShinLength, scale);

            Vector3 footForward = Quaternion.AngleAxis(footSplay * (side == 0 ? 1f : -1f), Vector3.up) * forward;
            feet[side].SetPositionAndRotation(end, Quaternion.LookRotation(footForward, Vector3.up));
            feet[side].localScale = Vector3.one * scale;
        }

        void UpdateHeading()
        {
            float headYaw = VRCameraRig.HeadingOf(VRDevices.Instance.HeadRotation);
            if (!yawInitialized)
            {
                bodyYaw = headYaw;
                yawInitialized = true;
                return;
            }

            // Shoulders slowly follow the head, faster while walking, and never lag past the deadzone
            float rate = stride > 0.02f ? 8f : 1.5f;
            bodyYaw += Mathf.DeltaAngle(bodyYaw, headYaw) * (1f - Mathf.Exp(-rate * Time.unscaledDeltaTime));
            float delta = Mathf.DeltaAngle(bodyYaw, headYaw);
            if (Mathf.Abs(delta) > bodyTurnDeadzone)
                bodyYaw = headYaw - Mathf.Sign(delta) * bodyTurnDeadzone;
        }

        void UpdateGait(float scale)
        {
            GameManager gm = GameManager.Instance;
            Vector3 velocity = gm.PlayerController.velocity;
            velocity.y = 0;
            float speed = velocity.magnitude;
            float dt = Time.deltaTime;

            walkSpeed = speed;
            groundVelocity = velocity;
            grounded = gm.PlayerMotor.IsGrounded;
            stepFeet = true;
            float targetStride = gm.PlayerMotor.IsGrounded ? Mathf.Clamp(speed * 0.07f, 0f, 0.2f) * scale : 0f;
            stride = Mathf.MoveTowards(stride, targetStride, dt * 1.5f);
            if (speed > 0.1f)
                moveDirection = Vector3.Slerp(moveDirection, velocity / speed, 1f - Mathf.Exp(-10f * dt));

            // Reason: tying step rate to stride made short steps spin. About two steps a second walking, three running.
            float cadence = Mathf.Lerp(1.5f, 2.6f, Mathf.Clamp01(speed / 4f));
            gaitPhase += cadence * dt * Mathf.PI;
            if (gaitPhase > Mathf.PI * 2f)
                gaitPhase -= Mathf.PI * 2f;
        }

        static float FeetHeight()
        {
            CharacterController controller = GameManager.Instance.PlayerController;
            Transform t = controller.transform;
            return t.position.y + (controller.center.y - controller.height * 0.5f) * t.lossyScale.y;
        }

        /// <summary>
        /// Two-bone IK (shoulder-elbow-wrist, hip-knee-ankle). The middle joint bends toward pole.
        /// Limbs stretch slightly to stay attached to a hand held at full reach, then fall short.
        /// </summary>
        static void SolveTwoBone(Vector3 rootJoint, Vector3 target, float upper, float lower, Vector3 pole, out Vector3 middle, out Vector3 end)
        {
            Vector3 toTarget = target - rootJoint;
            float distance = toTarget.magnitude;
            Vector3 direction = distance > 1e-4f ? toTarget / distance : Vector3.down;

            float stretch = Mathf.Clamp(distance / ((upper + lower) * 0.999f), 1f, maxLimbStretch);
            upper *= stretch;
            lower *= stretch;
            float reach = Mathf.Clamp(distance, Mathf.Abs(upper - lower) + 1e-4f, upper + lower - 1e-4f);

            float cosRoot = Mathf.Clamp((upper * upper + reach * reach - lower * lower) / (2f * upper * reach), -1f, 1f);
            Vector3 bend = Vector3.ProjectOnPlane(pole - rootJoint, direction);
            if (bend.sqrMagnitude < 1e-8f)
                bend = Vector3.ProjectOnPlane(Vector3.forward, direction);
            bend.Normalize();

            middle = rootJoint + direction * (upper * cosRoot) + bend * (upper * Mathf.Sqrt(1f - cosRoot * cosRoot));
            end = rootJoint + direction * reach;
        }

        static void PlaceSegment(Transform segment, Vector3 from, Vector3 to, Vector3 pole, float meshLength, float scale)
        {
            Vector3 axis = to - from;
            float length = axis.magnitude;
            if (length < 1e-4f)
                return;
            Vector3 bendSide = Vector3.ProjectOnPlane(pole - from, axis);
            segment.SetPositionAndRotation(from, Quaternion.LookRotation(axis, bendSide.sqrMagnitude > 1e-8f ? bendSide : Vector3.up));
            segment.localScale = new Vector3(scale, scale, length / meshLength);
        }

        static void PlaceRestHand(Transform hand, bool mirrored, Vector3 wrist, Vector3 toElbow, Vector3 backOfHand, float scale)
        {
            // Align the fist model's cuff axis with the forearm and the back of the hand outward
            Vector3 cuffStart = VRHandMesh.CuffStart;
            Vector3 cuffEnd = VRHandMesh.CuffEnd;
            Vector3 modelBack = Vector3.right;
            if (mirrored)
            {
                cuffStart.x = -cuffStart.x;
                cuffEnd.x = -cuffEnd.x;
                modelBack = Vector3.left;
            }

            Quaternion model = Quaternion.LookRotation((cuffEnd - cuffStart).normalized, modelBack);
            Quaternion world = Quaternion.LookRotation(toElbow, backOfHand);
            Quaternion rotation = world * Quaternion.Inverse(model);
            Vector3 wristLocal = Vector3.Lerp(cuffStart, cuffEnd, 0.55f) * scale;
            hand.SetPositionAndRotation(wrist - rotation * wristLocal, rotation);
            hand.localScale = Vector3.one * scale;
        }
    }
}
