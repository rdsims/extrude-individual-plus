FeatureScript 2960;
import(path : "onshape/std/geometry.fs", version : "2960.0");
export import(path : "onshape/std/boundingtype.gen.fs", version : "2960.0");
export import(path : "onshape/std/extrudeCommon.fs", version : "2960.0");
IconNamespace::import(path : "37f842dc7b2b915a863a471e/046f08d92b14fe339344e2a7/360e611d55972246e2504e08",
                      version : "fc709424cd45e318cb3c4eb6");

// This feature builds on the original Extrude Individual by Julia Schatz.
annotation {
    "Feature Type Name" : "Extrude Individual Plus",
    "Icon" : IconNamespace::BLOB_DATA,
    "Feature Type Description" : "Extrude selected sketch regions into separate new solid bodies."
}
export const extrudeIndividualPlus = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation {
            "Name" : "Faces and sketch regions to extrude",
            "Filter" : ((AllowFlattenedGeometry.YES && SketchObject.YES && EntityType.FACE) ||
                        (GeometryType.PLANE && AllowFlattenedGeometry.NO && EntityType.FACE)) &&
                        ConstructionObject.NO
        }
        definition.entities is Query;

        extrudeIndividualPlusEndPredicate(definition);
        extrudeIndividualPlusStartOffsetPredicate(definition);
        extrudeIndividualPlusDirectionPredicate(definition);

        if (definition.endBound == BoundingType.BLIND || definition.endBound == BoundingType.THROUGH_ALL)
        {
            annotation { "Name" : "Symmetric" }
            definition.symmetric is boolean;
        }

        annotation { "Name" : "Draft", "UIHint" : ["DISPLAY_SHORT", "FIRST_IN_ROW"] }
        definition.hasDraft is boolean;
        if (definition.hasDraft)
        {
            annotation { "Name" : "Draft angle", "UIHint" : UIHint.DISPLAY_SHORT }
            isAngle(definition.draftAngle, ANGLE_STRICT_90_BOUNDS);

            annotation { "Name" : "Opposite direction", "Column Name" : "Draft opposite direction",
                         "UIHint" : UIHint.OPPOSITE_DIRECTION_CIRCULAR }
            definition.draftPullDirection is boolean;
        }

        if (!isSymmetricExtrude(definition))
        {
            annotation { "Name" : "Second end position", "UIHint" : UIHint.FIRST_IN_ROW }
            definition.hasSecondDirection is boolean;

            annotation { "Group Name" : "Second end position", "Driving Parameter" : "hasSecondDirection",
                         "Collapsed By Default" : false }
            {
                if (definition.hasSecondDirection)
                {
                    annotation { "Name" : "End type", "Column Name" : "Second end type" }
                    definition.secondDirectionBound is BoundingType;

                    annotation { "Name" : "Opposite direction", "Column Name" : "Second opposite direction",
                                 "UIHint" : UIHint.OPPOSITE_DIRECTION, "Default" : true }
                    definition.secondDirectionOppositeDirection is boolean;

                    extrudeIndividualPlusSecondBoundsPredicate(definition);

                    if ((definition.secondDirectionOppositeDirection && !definition.oppositeDirection) ||
                        (!definition.secondDirectionOppositeDirection && definition.oppositeDirection))
                    {
                        annotation { "Name" : "Draft", "Column Name" : "Second draft",
                                     "UIHint" : ["DISPLAY_SHORT", "FIRST_IN_ROW"] }
                        definition.hasSecondDirectionDraft is boolean;
                        if (definition.hasSecondDirectionDraft)
                        {
                            annotation { "Name" : "Draft angle", "Column Name" : "Second draft angle",
                                         "UIHint" : UIHint.DISPLAY_SHORT }
                            isAngle(definition.secondDirectionDraftAngle, ANGLE_STRICT_90_BOUNDS);

                            annotation { "Name" : "Opposite direction",
                                         "Column Name" : "Second draft opposite direction",
                                         "UIHint" : UIHint.OPPOSITE_DIRECTION_CIRCULAR }
                            definition.secondDirectionDraftPullDirection is boolean;
                        }
                    }
                }
            }
        }
    }
    {
        const regions = evaluateQuery(context, definition.entities);
        if (size(regions) == 0)
        {
            throw regenError("Select one or more sketch regions or planar faces.", ["entities"]);
        }

        var firstEnd = undefined;
        var secondEnd = undefined;

        // Find one common up-to distance for each direction before creating any bodies.
        if (needsSharedEndDistance(definition.endBound))
        {
            firstEnd = findSharedEndDistance(context, regions, definition, false);
        }
        if (definition.hasSecondDirection && needsSharedEndDistance(definition.secondDirectionBound))
        {
            secondEnd = findSharedEndDistance(context, regions, definition, true);
        }

        // Each region is passed to the standard Extrude feature separately. Its New operation
        // is fixed below, so even adjacent regions remain separate bodies.
        for (var i = 0; i < size(regions); i += 1)
        {
            var extrudeDefinition = definition;
            extrudeDefinition.entities = regions[i];
            extrudeDefinition.bodyType = ExtendedToolBodyType.SOLID;
            extrudeDefinition.operationType = NewBodyOperationType.NEW;
            extrudeDefinition.defaultScope = true;

            if (firstEnd != undefined && i != firstEnd.regionIndex)
            {
                extrudeDefinition.endBound = BoundingType.BLIND;
                extrudeDefinition.depth = firstEnd.depth;
            }
            if (secondEnd != undefined && i != secondEnd.regionIndex)
            {
                extrudeDefinition.secondDirectionBound = BoundingType.BLIND;
                extrudeDefinition.secondDirectionDepth = secondEnd.depth;
            }

            const extrudeId = id + ("regionExtrude" ~ i);
            callSubfeatureAndProcessStatus(id, extrude, context, extrudeId, extrudeDefinition,
                { "featureParameterMap" : { "entities" : "entities" } });
        }
    });

/** Standard Extrude's end selector, direction toggle, and bounds. */
predicate extrudeIndividualPlusEndPredicate(definition is map)
{
    annotation { "Name" : "End type", "UIHint" : UIHint.REMEMBER_PREVIOUS_VALUE }
    definition.endBound is BoundingType;

    annotation { "Name" : "Opposite direction", "UIHint" : UIHint.OPPOSITE_DIRECTION }
    definition.oppositeDirection is boolean;

    extrudeIndividualPlusBoundsPredicate(definition);
}

/** Standard Extrude's bound controls, without field tolerancing. */
predicate extrudeIndividualPlusBoundsPredicate(definition is map)
{
    if (definition.endBound == BoundingType.BLIND)
    {
        annotation { "Name" : "Depth" }
        isLength(definition.depth, LENGTH_BOUNDS);
    }
    else if (definition.endBound == BoundingType.UP_TO_SURFACE)
    {
        annotation { "Name" : "Up to face",
                     "Filter" : (EntityType.FACE && SketchObject.NO && AllowMeshGeometry.YES) || BodyType.MATE_CONNECTOR,
                     "MaxNumberOfPicks" : 1 }
        definition.endBoundEntityFace is Query;
    }
    else if (definition.endBound == BoundingType.UP_TO_BODY)
    {
        annotation { "Name" : "Up to surface or part",
                     "Filter" : EntityType.BODY && (BodyType.SOLID || BodyType.SHEET) && SketchObject.NO && AllowMeshGeometry.YES,
                     "MaxNumberOfPicks" : 1 }
        definition.endBoundEntityBody is Query;
    }
    else if (definition.endBound == BoundingType.UP_TO_VERTEX)
    {
        annotation { "Name" : "Up to vertex or mate connector",
                     "Filter" : QueryFilterCompound.ALLOWS_VERTEX,
                     "MaxNumberOfPicks" : 1 }
        definition.endBoundEntityVertex is Query;
    }

    if (definition.endBound == BoundingType.UP_TO_NEXT ||
        definition.endBound == BoundingType.UP_TO_SURFACE ||
        definition.endBound == BoundingType.UP_TO_BODY ||
        definition.endBound == BoundingType.UP_TO_VERTEX)
    {
        annotation { "Name" : "Offset distance", "Column Name" : "Has offset",
                     "UIHint" : ["DISPLAY_SHORT", "FIRST_IN_ROW"] }
        definition.hasOffset is boolean;
        if (definition.hasOffset)
        {
            annotation { "Name" : "Offset distance", "UIHint" : "DISPLAY_SHORT" }
            isLength(definition.offsetDistance, LENGTH_BOUNDS);

            annotation { "Name" : "Opposite direction", "Column Name" : "Offset opposite direction",
                         "UIHint" : UIHint.OPPOSITE_DIRECTION }
            definition.offsetOppositeDirection is boolean;
        }
    }
}

/** Standard Extrude's second-direction bounds, without field tolerancing. */
predicate extrudeIndividualPlusSecondBoundsPredicate(definition is map)
{
    if (definition.secondDirectionBound == BoundingType.BLIND)
    {
        annotation { "Name" : "Depth", "Column Name" : "Second depth" }
        isLength(definition.secondDirectionDepth, LENGTH_BOUNDS);
    }
    else if (definition.secondDirectionBound == BoundingType.UP_TO_SURFACE)
    {
        annotation { "Name" : "Up to face", "Column Name" : "Second up to face",
                     "Filter" : (EntityType.FACE && SketchObject.NO && AllowMeshGeometry.YES) || BodyType.MATE_CONNECTOR,
                     "MaxNumberOfPicks" : 1 }
        definition.secondDirectionBoundEntityFace is Query;
    }
    else if (definition.secondDirectionBound == BoundingType.UP_TO_BODY)
    {
        annotation { "Name" : "Up to surface or part", "Column Name" : "Second up to surface or part",
                     "Filter" : EntityType.BODY && (BodyType.SOLID || BodyType.SHEET) && SketchObject.NO && AllowMeshGeometry.YES,
                     "MaxNumberOfPicks" : 1 }
        definition.secondDirectionBoundEntityBody is Query;
    }
    else if (definition.secondDirectionBound == BoundingType.UP_TO_VERTEX)
    {
        annotation { "Name" : "Up to vertex or mate connector",
                     "Column Name" : "Second up to vertex or mate connector",
                     "Filter" : QueryFilterCompound.ALLOWS_VERTEX,
                     "MaxNumberOfPicks" : 1 }
        definition.secondDirectionBoundEntityVertex is Query;
    }

    if (definition.secondDirectionBound == BoundingType.UP_TO_NEXT ||
        definition.secondDirectionBound == BoundingType.UP_TO_SURFACE ||
        definition.secondDirectionBound == BoundingType.UP_TO_BODY ||
        definition.secondDirectionBound == BoundingType.UP_TO_VERTEX)
    {
        annotation { "Name" : "Offset distance", "Column Name" : "Second direction has offset",
                     "UIHint" : ["DISPLAY_SHORT", "FIRST_IN_ROW"] }
        definition.hasSecondDirectionOffset is boolean;
        if (definition.hasSecondDirectionOffset)
        {
            annotation { "Name" : "Offset distance", "Column Name" : "Second offset distance",
                         "UIHint" : "DISPLAY_SHORT" }
            isLength(definition.secondDirectionOffsetDistance, LENGTH_BOUNDS);

            annotation { "Name" : "Opposite direction",
                         "Column Name" : "Second offset opposite direction",
                         "UIHint" : UIHint.OPPOSITE_DIRECTION }
            definition.secondDirectionOffsetOppositeDirection is boolean;
        }
    }
}

/** Standard Extrude's optional starting offset. */
predicate extrudeIndividualPlusStartOffsetPredicate(definition is map)
{
    annotation { "Name" : "Starting offset" }
    definition.startOffset is boolean;

    if (definition.startOffset)
    {
        annotation { "Group Name" : "Starting offset", "Driving Parameter" : "startOffset",
                     "Collapsed By Default" : false }
        {
            annotation { "Name" : "Starting offset bound" }
            definition.startOffsetBound is StartOffsetType;

            if (definition.startOffsetBound == StartOffsetType.BLIND)
            {
                annotation { "Name" : "Depth", "Column Name" : "Starting offset depth" }
                isLength(definition.startOffsetDistance, LENGTH_BOUNDS);

                annotation { "Name" : "Opposite direction",
                             "Column Name" : "Starting offset opposite direction",
                             "UIHint" : UIHint.OPPOSITE_DIRECTION }
                definition.startOffsetOppositeDirection is boolean;
            }
            else
            {
                annotation {
                    "Name" : "Entity",
                    "Filter" : (GeometryType.PLANE && EntityType.FACE) || EntityType.EDGE ||
                               EntityType.VERTEX || BodyType.MATE_CONNECTOR,
                    "MaxNumberOfPicks" : 1
                }
                definition.startOffsetEntity is Query;
            }
        }
    }
}

/** Standard Extrude's optional direction reference. */
predicate extrudeIndividualPlusDirectionPredicate(definition is map)
{
    annotation { "Name" : "Direction" }
    definition.hasExtrudeDirection is boolean;

    if (definition.hasExtrudeDirection)
    {
        annotation { "Group Name" : "Direction", "Driving Parameter" : "hasExtrudeDirection",
                     "Collapsed By Default" : false }
        {
            annotation { "Name" : "Extrude direction",
                         "Filter" : QueryFilterCompound.ALLOWS_DIRECTION || BodyType.MATE_CONNECTOR,
                         "MaxNumberOfPicks" : 1 }
            definition.extrudeDirection is Query;
        }
    }
}

/** Return whether this end type needs one shared length across the independent bodies. */
function needsSharedEndDistance(endBound is BoundingType) returns boolean
{
    return endBound == BoundingType.UP_TO_NEXT ||
           endBound == BoundingType.UP_TO_SURFACE ||
           endBound == BoundingType.UP_TO_BODY ||
           endBound == BoundingType.UP_TO_VERTEX ||
           endBound == BoundingType.THROUGH_ALL;
}

/**
 * Find the first selected region whose ray reaches the requested bound. The first region retains
 * the native bound; the measured length is applied as Blind to the other regions.
 */
function findSharedEndDistance(context is Context, regions is array, definition is map,
                               secondDirection is boolean) returns map
{
    const bound = secondDirection ? definition.secondDirectionBound : definition.endBound;

    for (var i = 0; i < size(regions); i += 1)
    {
        const baseDirection = extrudeIndividualPlusBaseDirection(context, definition, regions[i]);
        var direction = baseDirection;
        if (secondDirection)
        {
            if (definition.secondDirectionOppositeDirection)
            {
                direction = -baseDirection;
            }
        }
        else if (definition.oppositeDirection)
        {
            direction = -baseDirection;
        }

        var rayOrigin = evApproximateCentroid(context, { "entities" : regions[i] });

        if (definition.startOffset)
        {
            var startDistance = 0 * meter;
            if (definition.startOffsetBound == StartOffsetType.BLIND)
            {
                startDistance = definition.startOffsetDistance;
                if (definition.startOffsetOppositeDirection)
                {
                    startDistance = -startDistance;
                }
            }
            else if (!isQueryEmpty(context, definition.startOffsetEntity))
            {
                const closest = evDistance(context, {
                    "side0" : rayOrigin,
                    "side1" : definition.startOffsetEntity
                });
                startDistance = dot(closest.sides[1].point - rayOrigin, baseDirection);
            }
            rayOrigin += baseDirection * startDistance;
        }

        var depth;
        if (bound == BoundingType.UP_TO_VERTEX)
        {
            const vertexQuery = secondDirection ? definition.secondDirectionBoundEntityVertex :
                                                  definition.endBoundEntityVertex;
            const vertices = evaluateQuery(context, vertexQuery);
            if (size(vertices) > 0)
            {
                var targetPoint;
                if (size(evaluateQuery(context, qEntityFilter(vertexQuery, EntityType.VERTEX))) > 0)
                {
                    targetPoint = evVertexPoint(context, { "vertex" : vertices[0] });
                }
                else
                {
                    targetPoint = evMateConnector(context, { "mateConnector" : vertexQuery }).origin;
                }
                const projectedDistance = dot(targetPoint - rayOrigin, direction);
                if (projectedDistance > 0 * meter)
                {
                    depth = projectedDistance;
                }
            }
        }
        else if (bound == BoundingType.THROUGH_ALL && definition.symmetric && !secondDirection)
        {
            const forwardHits = evRaycast(context, {
                "entities" : extrudeIndividualBoundQuery(definition, false, bound),
                "ray" : line(rayOrigin, direction),
                "closest" : false
            });
            const backwardHits = evRaycast(context, {
                "entities" : extrudeIndividualBoundQuery(definition, false, bound),
                "ray" : line(rayOrigin, -direction),
                "closest" : false
            });
            var forwardDepth = 0 * meter;
            var backwardDepth = 0 * meter;
            for (var hit in forwardHits)
            {
                if (hit.distance > forwardDepth)
                {
                    forwardDepth = hit.distance;
                }
            }
            for (var hit in backwardHits)
            {
                if (hit.distance > backwardDepth)
                {
                    backwardDepth = hit.distance;
                }
            }
            if (forwardDepth > 0 * meter || backwardDepth > 0 * meter)
            {
                depth = forwardDepth + backwardDepth;
            }
        }
        else
        {
            const target = extrudeIndividualBoundQuery(definition, secondDirection, bound);
            if (!isQueryEmpty(context, target))
            {
                const hits = evRaycast(context, {
                    "entities" : target,
                    "ray" : line(rayOrigin, direction),
                    // Up to next may start on the target body's near face. Inspect every hit so
                    // the zero-distance boundary is skipped and the nearest positive hit wins.
                    "closest" : bound != BoundingType.THROUGH_ALL &&
                                bound != BoundingType.UP_TO_NEXT
                });
                for (var hit in hits)
                {
                    if (hit.distance > 0 * meter &&
                        (depth == undefined ||
                         (bound == BoundingType.THROUGH_ALL && hit.distance > depth) ||
                         (bound != BoundingType.THROUGH_ALL && hit.distance < depth)))
                    {
                        depth = hit.distance;
                    }
                }
            }
        }

        if (depth != undefined)
        {
            if (bound != BoundingType.THROUGH_ALL)
            {
                const hasOffset = secondDirection ? definition.hasSecondDirectionOffset : definition.hasOffset;
                if (hasOffset)
                {
                    const offset = secondDirection ? definition.secondDirectionOffsetDistance :
                                                     definition.offsetDistance;
                    const opposite = secondDirection ? definition.secondDirectionOffsetOppositeDirection :
                                                       definition.offsetOppositeDirection;
                    depth += opposite ? -offset : offset;
                }
            }
            return { "regionIndex" : i, "depth" : depth };
        }
    }

    throw regenError("No selected region reaches the requested end target.", [
        secondDirection ? "secondDirectionBound" : "endBound"
    ]);
}

/** Resolve the user's optional direction, aligned with the profile normal as Standard Extrude does. */
function extrudeIndividualPlusBaseDirection(context is Context, definition is map, region is Query) returns Vector
{
    const profileNormal = evPlane(context, { "face" : region }).normal;
    if (!definition.hasExtrudeDirection)
    {
        return profileNormal;
    }

    if (isQueryEmpty(context, definition.extrudeDirection))
    {
        throw regenError("Select an extrusion direction.", ["extrudeDirection"]);
    }

    var selectedDirection = extractDirection(context, definition.extrudeDirection);
    if (selectedDirection == undefined)
    {
        throw regenError("The selected entity does not define a direction.", ["extrudeDirection"]);
    }
    if (dot(selectedDirection, profileNormal) < 0)
    {
        selectedDirection = -selectedDirection;
    }
    return selectedDirection;
}

/** Return the target geometry query for one Standard Extrude bound selector. */
function extrudeIndividualBoundQuery(definition is map, secondDirection is boolean,
                                     bound is BoundingType) returns Query
{
    if (bound == BoundingType.UP_TO_NEXT || bound == BoundingType.THROUGH_ALL)
    {
        return qUnion([
            qAllModifiableSolidBodiesNoMesh(),
            qBodyType(qEverything(EntityType.BODY), BodyType.SHEET)
        ]);
    }
    if (bound == BoundingType.UP_TO_SURFACE)
    {
        return secondDirection ? definition.secondDirectionBoundEntityFace :
                                 definition.endBoundEntityFace;
    }
    if (bound == BoundingType.UP_TO_BODY)
    {
        return secondDirection ? definition.secondDirectionBoundEntityBody :
                                 definition.endBoundEntityBody;
    }
    return qNothing();
}
