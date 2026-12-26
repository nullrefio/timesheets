import React from 'react';
import { Composition } from 'remotion';
import { Video } from './Video';
import props from './props.json';

export const Root: React.FC = () => (
  <>
    {Object.entries(props as Record<string, any>).map(([name, p]) => (
      <Composition key={name} id={name} component={Video as any} durationInFrames={Math.max(p.total, 1)} fps={p.fps} width={p.w} height={p.h} defaultProps={{ cut: name }} />
    ))}
  </>
);
