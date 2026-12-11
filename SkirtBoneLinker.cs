using System;
using System.Collections.Generic;
using UnityEngine;

public class SkirtBoneLinker : MonoBehaviour
{
    [Serializable]
    public class BoneLink
    {
        [Tooltip("Hueso de la falda que quieres mover")]
        public Transform skirtBone;

        [Tooltip("Hueso del jugador que seguirá")]
        public Transform playerBone;

        [Tooltip("Copia la posición del hueso del jugador, conservando el desplazamiento inicial")]
        public bool copyPosition = true;

        [Tooltip("Copia la rotación del hueso del jugador, conservando la diferencia inicial")]
        public bool copyRotation = true;

        [NonSerialized] public Vector3 positionOffset;
        [NonSerialized] public Quaternion rotationOffset;
        [NonSerialized] public bool offsetInitialized;
    }

    [Header("Vinculaciones hueso por hueso")]
    public List<BoneLink> links = new List<BoneLink>();

    void Start()
    {
        // Guarda la pose inicial para mantener la separación original
        // entre la falda y el hueso correspondiente del jugador.
        foreach (BoneLink link in links)
        {
            if (link == null || link.skirtBone == null || link.playerBone == null)
                continue;

            link.positionOffset =
                Quaternion.Inverse(link.playerBone.rotation) *
                (link.skirtBone.position - link.playerBone.position);

            link.rotationOffset =
                Quaternion.Inverse(link.playerBone.rotation) *
                link.skirtBone.rotation;

            link.offsetInitialized = true;
        }
    }

    void LateUpdate()
    {
        // LateUpdate se ejecuta después de que el Animator haya movido los huesos.
        foreach (BoneLink link in links)
        {
            if (link == null || link.skirtBone == null || link.playerBone == null)
                continue;

            if (!link.offsetInitialized)
            {
                link.positionOffset =
                    Quaternion.Inverse(link.playerBone.rotation) *
                    (link.skirtBone.position - link.playerBone.position);

                link.rotationOffset =
                    Quaternion.Inverse(link.playerBone.rotation) *
                    link.skirtBone.rotation;

                link.offsetInitialized = true;
            }

            if (link.copyPosition)
            {
                link.skirtBone.position =
                    link.playerBone.position +
                    link.playerBone.rotation * link.positionOffset;
            }

            if (link.copyRotation)
            {
                link.skirtBone.rotation =
                    link.playerBone.rotation * link.rotationOffset;
            }
        }
    }
}