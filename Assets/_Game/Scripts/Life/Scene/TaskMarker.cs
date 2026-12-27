using CityGame.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Life.Scene
{
    /// <summary>The place the own player has to go to: a column of light that can be seen from far, and the thing to press E at.</summary>
    public sealed class TaskMarker : Interactable
    {
        private static TaskMarker instance;

        private TaskView shown;
        private Transform column;
        private MeshRenderer drawn;
        private BoxCollider box;

        public override string Prompt => shown == null || shown.prompt.Length == 0 ? null : shown.prompt;

        public static void Ensure()
        {
            if (instance == null)
            {
                GameObject go = new GameObject("TaskMarker");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<TaskMarker>();
                BoxCollider box = instance.box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(1.5f, 1.9f, 1.5f);
                box.center = new Vector3(0f, 0.95f, 0f);
                instance.Make();
            }
        }

        private void Make()
        {
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(beam.GetComponent<Collider>());
            beam.name = "Beam";
            column = beam.transform;
            column.SetParent(transform, false);
            drawn = beam.GetComponent<MeshRenderer>();
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            Material material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "TaskBeam" };
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.color = new Color(1f, 0.8f, 0.3f, 0.35f);
            drawn.sharedMaterial = material;
            gameObject.SetActive(false);
            LifeClient.Updated += Refresh;
        }

        private void OnDestroy()
        {
            LifeClient.Updated -= Refresh;
        }

        private void Refresh()
        {
            TaskView task = LifeClient.Task;
            shown = task;
            gameObject.SetActive(task.marker);
            if (task.marker)
            {
                transform.position = new Vector3(task.x, task.y, task.z);

                // Only a place to go to: it must not hide the van or the post that stands there.
                box.enabled = task.prompt.Length > 0;
            }
        }

        private void Update()
        {
            Camera eye = Camera.main;
            if (eye == null)
            {
                return;
            }
            // Thin and high from far away, only a ring at the feet when close: it never stands in the way.
            float distance = Vector3.Distance(eye.transform.position, transform.position);
            float tall = Mathf.Lerp(0.04f, 9f, Mathf.InverseLerp(6f, 30f, distance));
            float wide = Mathf.Lerp(1.1f, 0.5f, Mathf.InverseLerp(6f, 30f, distance)) * (1f + 0.06f * Mathf.Sin(Time.time * 3f));
            column.localScale = new Vector3(wide, tall, wide);
            column.localPosition = new Vector3(0f, tall, 0f);
        }

        public override void Interact(bool repeat)
        {
            if (shown != null && shown.prompt.Length > 0)
            {
                LifeNet.Instance?.Ask(LifeAsk.Spot, shown.spot);
            }
        }
    }
}
